<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use App\Models\Employee;
use App\Models\HolidayRecord;
use App\Models\LeaveBalance;
use App\Models\LeaveRequest;
use App\Models\LeaveTypeDefinition;
use App\Models\User;
use Illuminate\Database\Eloquent\Builder;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Str;

class LeaveRequestsController extends Controller
{
    private const LEAVE_TYPES = ['Annual', 'Sick', 'Personal', 'Parental', 'Unpaid'];
    private const STATUSES = ['Pending', 'Approved', 'Rejected'];

    public function index(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'status' => ['sometimes', 'nullable', 'string', 'in:'.implode(',', self::STATUSES)],
            'employeeId' => ['sometimes', 'nullable', 'integer'],
            'page' => ['sometimes', 'integer', 'min:1'],
            'pageSize' => ['sometimes', 'integer', 'min:1', 'max:200'],
        ]);
        $scope = $this->scopedEmployeeIds($request->user());
        if ($scope !== null && isset($validated['employeeId']) && ! in_array((int) $validated['employeeId'], $scope, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }

        $query = LeaveRequest::query()->with(['employee.department']);
        if ($scope !== null) {
            $scope === [] ? $query->whereRaw('1 = 0') : $query->whereIn('employee_id', $scope);
        }
        if (! empty($validated['status'])) {
            $query->where('status', $validated['status']);
        }
        if (isset($validated['employeeId'])) {
            $query->where('employee_id', $validated['employeeId']);
        }
        $query->orderByDesc('created_at')->orderByDesc('id');
        if (isset($validated['page'], $validated['pageSize'])) {
            $query->skip(((int) $validated['page'] - 1) * min(200, (int) $validated['pageSize']))
                ->take(min(200, (int) $validated['pageSize']));
        }

        return response()->json($query->get()->map(fn (LeaveRequest $leave): array => $this->leaveToApi($leave)));
    }

    public function store(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'employeeId' => ['required', 'integer'],
            'leaveType' => ['required', 'string', 'in:'.implode(',', self::LEAVE_TYPES)],
            'startDate' => ['required', 'date'],
            'endDate' => ['required', 'date'],
            'reason' => ['required', 'string', 'max:300'],
        ]);
        if ($validated['endDate'] < $validated['startDate']) {
            return response()->json(['message' => 'End date cannot be earlier than start date.'], 400);
        }
        $scope = $this->scopedEmployeeIds($request->user());
        if ($scope !== null && ! in_array((int) $validated['employeeId'], $scope, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        if (! Employee::query()->whereKey($validated['employeeId'])->exists()) {
            return response()->json(['message' => 'Selected employee does not exist.'], 400);
        }

        $leave = LeaveRequest::query()->create([
            'employee_id' => $validated['employeeId'],
            'leave_type' => $validated['leaveType'],
            'start_date' => $validated['startDate'],
            'end_date' => $validated['endDate'],
            'reason' => trim($validated['reason']),
            'status' => 'Pending',
        ]);
        $leave->load('employee.department');
        $this->audit($request, 'leave.created', $leave, [
            'employeeId' => $leave->employee_id,
            'leaveType' => $leave->leave_type,
            'startDate' => $leave->start_date->format('Y-m-d'),
            'endDate' => $leave->end_date->format('Y-m-d'),
        ]);

        return response()->json($this->leaveToApi($leave));
    }

    public function apply(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'employeeId' => ['required', 'integer'],
            'leaveTypeId' => ['sometimes', 'nullable', 'integer'],
            'leaveType' => ['sometimes', 'string', 'in:'.implode(',', self::LEAVE_TYPES)],
            'startDate' => ['required', 'date'],
            'endDate' => ['required', 'date'],
            'isHalfDay' => ['sometimes', 'boolean'],
            'halfDaySession' => ['sometimes', 'nullable', 'string', 'max:24'],
            'reason' => ['required', 'string', 'max:300'],
            'supportingDocumentUrl' => ['sometimes', 'nullable', 'string', 'max:300'],
        ]);
        $scope = $this->scopedEmployeeIds($request->user());
        if ($scope !== null && ! in_array((int) $validated['employeeId'], $scope, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        if (! Employee::query()->whereKey($validated['employeeId'])->exists()) {
            return response()->json(['message' => 'Selected employee does not exist.'], 404);
        }

        $start = $validated['startDate'];
        $end = $validated['endDate'];
        $halfDay = $validated['isHalfDay'] ?? false;
        if ($end < $start) {
            return response()->json(['message' => 'End date cannot be earlier than start date.'], 400);
        }
        if ($halfDay && $start !== $end) {
            return response()->json(['message' => 'Half-day leave must have the same start and end date.'], 400);
        }

        $leaveType = isset($validated['leaveTypeId'])
            ? LeaveTypeDefinition::query()->find($validated['leaveTypeId'])
            : LeaveTypeDefinition::query()->where('code', strtoupper($validated['leaveType'] ?? 'Annual'))->first();
        if (isset($validated['leaveTypeId']) && $leaveType === null) {
            return response()->json(['message' => 'Selected leave type does not exist.'], 400);
        }

        $workingDays = $this->workingDays($start, $end, $halfDay);
        if ($workingDays <= 0) {
            return response()->json(['message' => 'Selected date range contains only holidays or weekly offs.'], 400);
        }

        $leave = DB::transaction(function () use ($validated, $leaveType, $workingDays, $request): LeaveRequest|array {
            $overlap = LeaveRequest::query()
                ->where('employee_id', $validated['employeeId'])
                ->whereIn('status', ['Pending', 'Approved'])
                ->whereDate('start_date', '<=', $validated['endDate'])
                ->whereDate('end_date', '>=', $validated['startDate'])
                ->lockForUpdate()
                ->exists();
            if ($overlap) {
                return ['error' => 'You already have a pending or approved leave overlapping these dates.', 'status' => 409];
            }

            if ($leaveType?->is_paid) {
                $year = (int) substr($validated['startDate'], 0, 4);
                $balance = $this->getOrCreateBalance((int) $validated['employeeId'], $leaveType, $year, true);
                if ($balance->allocated_days - $balance->used_days - $balance->pending_days < $workingDays) {
                    return [
                        'error' => "Insufficient {$leaveType->name} balance. Requested {$workingDays} day(s), available ".max(0, $balance->allocated_days - $balance->used_days - $balance->pending_days).'.',
                        'status' => 400,
                    ];
                }
                $balance->increment('pending_days', $workingDays);
            }

            $leave = LeaveRequest::query()->create([
                'employee_id' => $validated['employeeId'],
                'leave_type' => $validated['leaveType'] ?? 'Annual',
                'leave_type_id' => $leaveType?->id,
                'start_date' => $validated['startDate'],
                'end_date' => $validated['endDate'],
                'is_half_day' => $validated['isHalfDay'] ?? false,
                'half_day_session' => $validated['halfDaySession'] ?? null,
                'calculated_days' => $workingDays,
                'supporting_document_url' => $validated['supportingDocumentUrl'] ?? null,
                'reason' => trim($validated['reason']),
                'status' => 'Pending',
            ]);
            $leave->load('employee.department');

            return $leave;
        });

        if (is_array($leave)) {
            return response()->json(['message' => $leave['error']], $leave['status']);
        }

        $this->audit($request, 'leave.applied', $leave, [
            'employeeId' => $leave->employee_id,
            'leaveType' => $leave->leave_type,
            'startDate' => $leave->start_date->format('Y-m-d'),
            'endDate' => $leave->end_date->format('Y-m-d'),
            'calculatedDays' => $leave->calculated_days,
            'approvalInstanceId' => null,
        ]);

        return response()->json($this->leaveToApi($leave));
    }

    public function cancel(Request $request, int $id): JsonResponse
    {
        $scope = $this->scopedEmployeeIds($request->user());
        $leave = LeaveRequest::query()->find($id);
        if ($leave === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        if ($scope !== null && ! in_array((int) $leave->employee_id, $scope, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }

        $cancelled = DB::transaction(function () use ($leave): bool {
            $locked = LeaveRequest::query()->whereKey($leave->id)->lockForUpdate()->first();
            if ($locked === null || $locked->status !== 'Pending') {
                return false;
            }
            $locked->update([
                'status' => 'Rejected',
                'cancelled_at_utc' => now(),
                'reviewer_note' => 'Cancelled by requester.',
            ]);
            $this->finalizeBalance($locked, false);

            return true;
        });
        if (! $cancelled) {
            return response()->json(['message' => 'Only pending leave requests can be cancelled.'], 409);
        }

        $leave->refresh()->load('employee.department');
        $this->audit($request, 'leave.cancelled', $leave);

        return response()->json($this->leaveToApi($leave));
    }

    public function review(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'status' => ['required', 'string', 'in:Approved,Rejected'],
            'reviewedBy' => ['sometimes', 'nullable', 'string', 'max:120'],
            'reviewerNote' => ['sometimes', 'nullable', 'string', 'max:240'],
        ]);
        $leave = LeaveRequest::query()->find($id);
        if ($leave === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $scope = $this->scopedEmployeeIds($request->user());
        if ($scope !== null && ! in_array((int) $leave->employee_id, $scope, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $user = $request->user();
        if ($user->role !== 'SuperAdmin' && $this->ownEmployeeId($user) === (int) $leave->employee_id) {
            return response()->json(['message' => 'You cannot review your own leave request.'], 403);
        }

        $updated = DB::transaction(function () use ($leave, $validated): LeaveRequest|false {
            $locked = LeaveRequest::query()->whereKey($leave->id)->lockForUpdate()->first();
            if ($locked === null || $locked->status !== 'Pending') {
                return false;
            }
            $locked->update([
                'status' => $validated['status'],
                'reviewed_by' => trim($validated['reviewedBy'] ?? '') ?: 'HR Admin',
                'reviewer_note' => isset($validated['reviewerNote']) ? trim($validated['reviewerNote']) : null,
            ]);
            $this->finalizeBalance($locked, $validated['status'] === 'Approved');
            if ($validated['status'] === 'Approved' && $locked->start_date->toDateString() <= now()->utc()->toDateString()
                && $locked->end_date->toDateString() >= now()->utc()->toDateString()) {
                Employee::query()->whereKey($locked->employee_id)->update(['status' => 'OnLeave']);
            }

            return $locked;
        });
        if ($updated === false) {
            return response()->json(['message' => 'Leave request is already reviewed and cannot be reviewed again.'], 409);
        }

        $updated->load('employee.department');
        $this->audit($request, 'leave.reviewed', $updated, ['status' => 'Pending'], [
            'status' => $updated->status,
            'reviewedBy' => $updated->reviewed_by,
            'reviewerNote' => $updated->reviewer_note,
        ]);

        return response()->json($this->leaveToApi($updated));
    }

    public function types(): JsonResponse
    {
        return response()->json(LeaveTypeDefinition::query()->orderBy('id')->get()->map(fn (LeaveTypeDefinition $type): array => $this->typeToApi($type)));
    }

    public function createType(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'name' => ['required', 'string', 'max:60'],
            'code' => ['required', 'string', 'max:20'],
            'annualQuotaDays' => ['sometimes', 'numeric', 'min:0', 'max:365'],
            'isPaid' => ['sometimes', 'boolean'],
            'allowHalfDay' => ['sometimes', 'boolean'],
            'requiresDocument' => ['sometimes', 'boolean'],
            'maxConsecutiveDays' => ['sometimes', 'nullable', 'integer', 'min:1', 'max:65535'],
            'isActive' => ['sometimes', 'boolean'],
        ]);
        $code = Str::upper(trim($validated['code']));
        if (LeaveTypeDefinition::query()->where('code', $code)->exists()) {
            return response()->json(['message' => "Leave type code '{$code}' already exists."], 409);
        }
        $type = LeaveTypeDefinition::query()->create([
            'name' => trim($validated['name']),
            'code' => $code,
            'annual_quota_days' => $validated['annualQuotaDays'] ?? 12,
            'is_paid' => $validated['isPaid'] ?? true,
            'allow_half_day' => $validated['allowHalfDay'] ?? true,
            'requires_document' => $validated['requiresDocument'] ?? false,
            'max_consecutive_days' => $validated['maxConsecutiveDays'] ?? null,
            'is_active' => $validated['isActive'] ?? true,
        ]);

        return response()->json($this->typeToApi($type));
    }

    public function balances(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'employeeId' => ['sometimes', 'nullable', 'integer'],
            'year' => ['sometimes', 'nullable', 'integer', 'min:1900', 'max:9999'],
        ]);
        $user = $request->user();
        $employeeId = isset($validated['employeeId']) ? (int) $validated['employeeId'] : $this->ownEmployeeId($user);
        if ($employeeId === null || ! Employee::query()->whereKey($employeeId)->exists()) {
            return response()->json([]);
        }

        $scope = $this->scopedEmployeeIds($user);
        if ($scope !== null && ! in_array($employeeId, $scope, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }

        $year = $validated['year'] ?? now()->utc()->year;
        $types = LeaveTypeDefinition::query()->where('is_active', true)->get();
        foreach ($types as $type) {
            $this->getOrCreateBalance($employeeId, $type, $year, false);
        }
        $balances = LeaveBalance::query()
            ->where('employee_id', $employeeId)
            ->where('year', $year)
            ->orderBy('leave_type_id')
            ->get()
            ->map(fn (LeaveBalance $balance): array => $this->balanceToApi($balance));

        return response()->json($balances);
    }

    public function holidays(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'year' => ['sometimes', 'nullable', 'integer', 'min:1900', 'max:9999'],
        ]);
        $query = HolidayRecord::query()->orderBy('date');
        if (isset($validated['year'])) {
            $query->whereYear('date', $validated['year']);
        }

        return response()->json($query->get()->map(fn (HolidayRecord $holiday): array => $this->holidayToApi($holiday)));
    }

    public function createHoliday(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'name' => ['required', 'string', 'max:100'],
            'date' => ['required', 'date'],
            'country' => ['sometimes', 'nullable', 'string', 'max:80'],
            'isOptional' => ['sometimes', 'boolean'],
            'description' => ['sometimes', 'nullable', 'string', 'max:200'],
        ]);
        $holiday = HolidayRecord::query()->create([
            'name' => trim($validated['name']),
            'date' => $validated['date'],
            'country' => $validated['country'] ?? 'United States',
            'is_optional' => $validated['isOptional'] ?? false,
            'description' => $validated['description'] ?? '',
        ]);

        return response()->json($this->holidayToApi($holiday));
    }

    public function deleteHoliday(int $id): JsonResponse
    {
        $holiday = HolidayRecord::query()->find($id);
        if ($holiday === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $holiday->delete();

        return response()->json(status: 204);
    }

    private function scopedEmployeeIds(User $user): ?array
    {
        if (in_array($user->role, ['HR', 'SuperAdmin'], true)) {
            return null;
        }
        $ownId = $this->ownEmployeeId($user);
        if (in_array($user->role, ['Manager', 'TeamLeader'], true)) {
            $departmentId = $user->department_id;
            if ($departmentId === null && $ownId !== null) {
                $departmentId = Employee::query()->whereKey($ownId)->value('department_id');
            }

            return $departmentId === null
                ? []
                : Employee::query()->where('department_id', $departmentId)->pluck('id')->map(fn ($id): int => (int) $id)->all();
        }

        return $ownId === null ? [] : [$ownId];
    }

    private function ownEmployeeId(User $user): ?int
    {
        if ($user->employee_id !== null) {
            return (int) $user->employee_id;
        }
        $id = Employee::query()->whereRaw('LOWER(email) = ?', [Str::lower(trim($user->email))])->value('id');

        return $id === null ? null : (int) $id;
    }

    private function getOrCreateBalance(int $employeeId, LeaveTypeDefinition $type, int $year, bool $lock): LeaveBalance
    {
        $query = LeaveBalance::query()
            ->where('employee_id', $employeeId)
            ->where('leave_type_id', $type->id)
            ->where('year', $year);
        if ($lock) {
            $query->lockForUpdate();
        }
        $balance = $query->first();
        if ($balance !== null) {
            return $balance;
        }

        return LeaveBalance::query()->create([
            'employee_id' => $employeeId,
            'leave_type_id' => $type->id,
            'leave_type_code' => $type->code,
            'leave_type_name' => $type->name,
            'year' => $year,
            'allocated_days' => $type->annual_quota_days,
            'used_days' => 0,
            'pending_days' => 0,
        ]);
    }

    private function workingDays(string $start, string $end, bool $halfDay): float
    {
        if ($halfDay) {
            return 0.5;
        }

        $configured = DB::table('company_settings')->where('id', 1)->value('working_days');
        $workingDays = is_string($configured) ? json_decode($configured, true) : $configured;
        if (! is_array($workingDays) || $workingDays === []) {
            $workingDays = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'];
        }
        $holidays = HolidayRecord::query()
            ->whereDate('date', '>=', $start)
            ->whereDate('date', '<=', $end)
            ->where('is_optional', false)
            ->pluck('date')
            ->map(fn ($date): string => substr((string) $date, 0, 10))
            ->flip();

        $count = 0;
        $current = \Carbon\CarbonImmutable::parse($start);
        $last = \Carbon\CarbonImmutable::parse($end);
        while ($current->lte($last)) {
            if (in_array($current->format('l'), $workingDays, true) && ! $holidays->has($current->toDateString())) {
                $count++;
            }
            $current = $current->addDay();
        }

        return (float) $count;
    }

    private function finalizeBalance(LeaveRequest $leave, bool $approved): void
    {
        if ($leave->leave_type_id === null || $leave->calculated_days === null) {
            return;
        }
        $balance = LeaveBalance::query()
            ->where('employee_id', $leave->employee_id)
            ->where('leave_type_id', $leave->leave_type_id)
            ->where('year', $leave->start_date->year)
            ->lockForUpdate()
            ->first();
        if ($balance === null) {
            return;
        }

        $balance->pending_days = max(0, $balance->pending_days - $leave->calculated_days);
        if ($approved) {
            $balance->used_days += $leave->calculated_days;
        }
        $balance->save();
    }

    private function leaveToApi(LeaveRequest $leave): array
    {
        $employee = $leave->employee;

        return [
            'id' => $leave->id,
            'employeeId' => $leave->employee_id,
            'employeeName' => $employee ? trim($employee->first_name.' '.$employee->last_name) : '',
            'departmentName' => $employee?->department?->name ?? '',
            'leaveType' => $leave->leave_type,
            'startDate' => $leave->start_date?->format('Y-m-d'),
            'endDate' => $leave->end_date?->format('Y-m-d'),
            'totalDays' => max(1, $leave->start_date->diffInDays($leave->end_date) + 1),
            'reason' => $leave->reason,
            'status' => $leave->status,
            'reviewedBy' => $leave->reviewed_by,
            'reviewerNote' => $leave->reviewer_note,
            'createdAtUtc' => $leave->created_at?->toISOString(),
            'leaveTypeId' => $leave->leave_type_id,
            'isHalfDay' => $leave->is_half_day,
            'halfDaySession' => $leave->half_day_session,
            'calculatedDays' => $leave->calculated_days,
            'supportingDocumentUrl' => $leave->supporting_document_url,
            'approvalInstanceId' => $leave->approval_instance_id,
            'cancelledAtUtc' => $leave->cancelled_at_utc?->toISOString(),
        ];
    }

    private function typeToApi(LeaveTypeDefinition $type): array
    {
        return [
            'id' => $type->id,
            'name' => $type->name,
            'code' => $type->code,
            'annualQuotaDays' => $type->annual_quota_days,
            'isPaid' => $type->is_paid,
            'allowHalfDay' => $type->allow_half_day,
            'requiresDocument' => $type->requires_document,
            'maxConsecutiveDays' => $type->max_consecutive_days,
            'isActive' => $type->is_active,
        ];
    }

    private function balanceToApi(LeaveBalance $balance): array
    {
        return [
            'id' => $balance->id,
            'employeeId' => $balance->employee_id,
            'leaveTypeId' => $balance->leave_type_id,
            'leaveTypeCode' => $balance->leave_type_code,
            'leaveTypeName' => $balance->leave_type_name,
            'year' => $balance->year,
            'allocatedDays' => $balance->allocated_days,
            'usedDays' => $balance->used_days,
            'pendingDays' => $balance->pending_days,
            'availableDays' => $balance->available_days,
        ];
    }

    private function holidayToApi(HolidayRecord $holiday): array
    {
        return [
            'id' => $holiday->id,
            'name' => $holiday->name,
            'date' => $holiday->date?->format('Y-m-d'),
            'country' => $holiday->country,
            'isOptional' => $holiday->is_optional,
            'description' => $holiday->description ?? '',
        ];
    }

    private function audit(Request $request, string $action, ?LeaveRequest $leave = null, ?array $after = null, ?array $before = null): void
    {
        $user = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $user?->id,
            'actor_email' => $user?->email ?? 'system',
            'actor_role' => $user?->role ?? 'unknown',
            'action' => $action,
            'module' => 'Leaves',
            'entity_type' => 'LeaveRequest',
            'entity_id' => $leave === null ? null : (string) $leave->id,
            'before_json' => $before === null ? null : json_encode($before, JSON_THROW_ON_ERROR),
            'after_json' => $after === null ? null : json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'timestamp_utc' => now(),
        ]);
    }
}
