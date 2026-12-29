<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AttendanceCorrection;
use App\Models\AttendanceRecord;
use App\Models\AuditLog;
use App\Models\OfficeLocation;
use App\Models\ShiftDefinition;
use App\Models\User;
use App\Services\AttendanceService;
use Carbon\Carbon;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Collection;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Str;
use Symfony\Component\HttpFoundation\Response;

class AttendanceController extends Controller
{
    public function __construct(private readonly AttendanceService $attendance) {}

    public function index(Request $request): JsonResponse
    {
        $filters = $request->validate([
            'date' => ['sometimes', 'nullable', 'date_format:Y-m-d'],
            'startDate' => ['sometimes', 'nullable', 'date_format:Y-m-d'],
            'endDate' => ['sometimes', 'nullable', 'date_format:Y-m-d'],
            'employeeId' => ['sometimes', 'nullable', 'integer', 'min:1'],
            'departmentId' => ['sometimes', 'nullable', 'integer', 'min:1'],
            'status' => ['sometimes', 'nullable', 'in:Present,Remote,Late,HalfDay,Absent'],
            'page' => ['sometimes', 'nullable', 'integer'],
            'pageSize' => ['sometimes', 'nullable', 'integer'],
        ]);
        if ($this->rangeIsInvalid($filters)) {
            return response()->json(['message' => 'Start date cannot be later than end date.'], 400);
        }

        $user = $request->user();
        $scopedIds = $this->attendance->scopedEmployeeIds($user);
        if ($scopedIds !== null && isset($filters['employeeId']) && ! in_array((int) $filters['employeeId'], $scopedIds, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }

        $query = $this->attendance->queryAttendance($filters, $scopedIds);
        if (isset($filters['page'], $filters['pageSize'])) {
            $page = max(1, (int) $filters['page']);
            $pageSize = max(1, min(200, (int) $filters['pageSize']));
            $query->skip(($page - 1) * $pageSize)->take($pageSize);
        }

        $canViewAllGps = $this->canManageAttendance($user);
        $ownId = $this->attendance->ownEmployeeId($user);

        return response()->json($query->get()->map(
            fn (AttendanceRecord $record): array => $this->recordData(
                $record,
                $canViewAllGps || (int) $record->employee_id === $ownId,
            ),
        ));
    }

    public function export(Request $request): Response
    {
        $filters = $request->validate([
            'startDate' => ['sometimes', 'nullable', 'date_format:Y-m-d'],
            'endDate' => ['sometimes', 'nullable', 'date_format:Y-m-d'],
            'employeeId' => ['sometimes', 'nullable', 'integer', 'min:1'],
            'departmentId' => ['sometimes', 'nullable', 'integer', 'min:1'],
            'status' => ['sometimes', 'nullable', 'in:Present,Remote,Late,HalfDay,Absent'],
        ]);
        if ($this->rangeIsInvalid($filters)) {
            return response()->json(['message' => 'Start date cannot be later than end date.'], 400);
        }

        $user = $request->user();
        $scopedIds = $this->attendance->scopedEmployeeIds($user);
        if ($scopedIds !== null && isset($filters['employeeId']) && ! in_array((int) $filters['employeeId'], $scopedIds, true)) {
            return response('', 403);
        }

        $csv = [
            'Date,EmployeeCode,EmployeeName,Department,Method,Shift,CheckIn,CheckOut,BreakMinutes,WorkedMinutes,OvertimeMinutes,LateMinutes,GpsStatus,Status,Notes',
        ];
        $this->attendance->queryAttendance($filters, $scopedIds)->chunk(500, function (Collection $records) use (&$csv): void {
            foreach ($records as $record) {
                $data = $this->recordData($record, true);
                $gps = $data['checkInLocation']['verificationStatus'] ?? 'NotRequired';
                $columns = [
                    $data['date'],
                    $data['employeeCode'],
                    $data['employeeName'],
                    $data['departmentName'],
                    $data['method'],
                    $data['shiftName'] ?? '',
                    $data['checkInTime'] ?? '',
                    $data['checkOutTime'] ?? '',
                    (string) $data['totalBreakMinutes'],
                    (string) $data['workedMinutes'],
                    (string) $data['overtimeMinutes'],
                    (string) $data['lateByMinutes'],
                    $gps,
                    $data['status'],
                    $data['notes'],
                ];
                $csv[] = implode(',', array_map(fn (string $value): string => $this->csvEscape($value), $columns));
            }
        });

        return response(implode("\r\n", $csv)."\r\n", 200, [
            'Content-Type' => 'text/csv; charset=utf-8',
            'Content-Disposition' => 'attachment; filename="attendance-'.Carbon::now('UTC')->format('Ymd').'.csv"',
        ]);
    }

    public function checkIn(Request $request): JsonResponse
    {
        $data = $this->validateCheckInOut($request);
        $employeeId = $this->ensureCurrentEmployee($request->user());
        if ($employeeId === null) {
            return response()->json(['message' => 'User email claim is missing.'], 401);
        }
        $result = $this->attendance->checkIn($employeeId, $data);
        if (isset($result['error'])) {
            return response()->json(['message' => $result['error']], $result['status']);
        }

        $record = $result['record'];
        $this->audit($request, 'attendance.checkin', $record, null, [
            'date' => $record->date->toDateString(),
            'method' => $record->method,
            'checkInTime' => $record->check_in_time,
            'gps' => $record->check_in_location['verificationStatus'] ?? null,
        ]);

        return response()->json($this->recordData($record, true));
    }

    public function checkOut(Request $request): JsonResponse
    {
        $data = $this->validateCheckInOut($request);
        $employeeId = $this->ensureCurrentEmployee($request->user());
        if ($employeeId === null) {
            return response()->json(['message' => 'User email claim is missing.'], 401);
        }
        $result = $this->attendance->checkOut($employeeId, $data);
        if (isset($result['error'])) {
            return response()->json(['message' => $result['error']], $result['status']);
        }

        $record = $result['record'];
        $this->audit($request, 'attendance.checkout', $record, null, [
            'date' => $record->date->toDateString(),
            'checkOutTime' => $record->check_out_time,
            'workedMinutes' => $record->worked_minutes,
            'overtimeMinutes' => $record->overtime_minutes,
        ]);

        return response()->json($this->recordData($record, true));
    }

    public function startBreak(Request $request): JsonResponse
    {
        $data = $request->validate(['label' => ['sometimes', 'nullable', 'string', 'max:60']]);
        $employeeId = $this->ensureCurrentEmployee($request->user());
        if ($employeeId === null) {
            return response()->json(['message' => 'User email claim is missing.'], 401);
        }
        $result = $this->attendance->startBreak($employeeId, $data['label'] ?? 'Break');

        return $this->attendanceResult($result);
    }

    public function endBreak(Request $request): JsonResponse
    {
        $employeeId = $this->ensureCurrentEmployee($request->user());
        if ($employeeId === null) {
            return response()->json(['message' => 'User email claim is missing.'], 401);
        }

        return $this->attendanceResult($this->attendance->endBreak($employeeId));
    }

    public function store(Request $request): JsonResponse
    {
        $data = $request->validate([
            'employeeId' => ['required', 'integer', 'min:1', 'exists:employees,id'],
            'date' => ['sometimes', 'date_format:Y-m-d'],
            'checkInTime' => ['sometimes', 'nullable', 'string', 'max:40'],
            'checkOutTime' => ['sometimes', 'nullable', 'string', 'max:40'],
            'status' => ['sometimes', 'in:Present,Remote,Late,HalfDay,Absent'],
            'notes' => ['sometimes', 'nullable', 'string', 'max:200'],
        ]);
        $data['date'] ??= now()->toDateString();
        $record = $this->attendance->recordAttendance($data);
        $this->audit($request, 'attendance.upserted', $record, null, [
            'employeeId' => $record->employee_id,
            'date' => $record->date->toDateString(),
            'checkInTime' => $record->check_in_time,
            'checkOutTime' => $record->check_out_time,
            'status' => $record->status,
        ]);

        return response()->json($this->recordData($record, true));
    }

    public function recordSelf(Request $request): JsonResponse
    {
        if (blank($request->user()->email)) {
            return response()->json(['message' => 'User email claim is missing.'], 401);
        }
        $result = $this->attendance->recordSelf($request->user());
        if (isset($result['error'])) {
            return response()->json(['message' => $result['error']], $result['status']);
        }

        $record = $result['record'];
        $this->audit($request, 'attendance.self_'.Str::lower($result['action']), $record, null, [
            'date' => $record->date->toDateString(),
            'action' => $result['action'],
        ]);

        return response()->json([
            'action' => $result['action'],
            'record' => $this->recordData($record, true),
        ]);
    }

    public function destroy(Request $request, int $id): Response
    {
        if (! $this->attendance->deleteAttendance($id)) {
            return response()->json(status: 404);
        }
        $this->audit($request, 'attendance.deleted', null, null, null, (string) $id);

        return response()->json(status: 204);
    }

    public function offices(): JsonResponse
    {
        return response()->json($this->attendance->offices()->map(fn (OfficeLocation $office): array => $this->officeData($office)));
    }

    public function createOffice(Request $request): JsonResponse
    {
        $data = $this->validateOffice($request);
        $office = $this->attendance->createOffice($data);

        return response()->json($this->officeData($office));
    }

    public function updateOffice(Request $request, int $id): JsonResponse
    {
        $data = $this->validateOffice($request);
        $office = $this->attendance->updateOffice($id, $data);

        return $office === null
            ? response()->json(status: 404)
            : response()->json($this->officeData($office));
    }

    public function deleteOffice(int $id): Response
    {
        return $this->attendance->deleteOffice($id)
            ? response()->json(status: 204)
            : response()->json(status: 404);
    }

    public function shifts(): JsonResponse
    {
        return response()->json($this->attendance->shifts()->map(fn (ShiftDefinition $shift): array => $this->shiftData($shift)));
    }

    public function createShift(Request $request): JsonResponse
    {
        $result = $this->attendance->createShift($this->validateShift($request));
        if (isset($result['error'])) {
            return response()->json(['message' => $result['error']], $result['status']);
        }

        return response()->json($this->shiftData($result['shift']));
    }

    public function updateShift(Request $request, int $id): JsonResponse
    {
        $result = $this->attendance->updateShift($id, $this->validateShift($request));
        if (isset($result['error'])) {
            return response()->json(['message' => $result['error']], $result['status']);
        }

        return $result['shift'] === null
            ? response()->json(status: 404)
            : response()->json($this->shiftData($result['shift']));
    }

    public function deleteShift(int $id): Response
    {
        return $this->attendance->deleteShift($id)
            ? response()->json(status: 204)
            : response()->json(status: 404);
    }

    public function corrections(Request $request): JsonResponse
    {
        $records = $this->attendance->corrections($this->attendance->scopedEmployeeIds($request->user()));

        return response()->json($records->map(fn (AttendanceCorrection $correction): array => $this->correctionData($correction)));
    }

    public function createCorrection(Request $request): JsonResponse
    {
        $data = $request->validate([
            'date' => ['required', 'date_format:Y-m-d'],
            'requestedCheckInTime' => ['sometimes', 'nullable', 'string', 'max:40'],
            'requestedCheckOutTime' => ['sometimes', 'nullable', 'string', 'max:40'],
            'requestedStatus' => ['sometimes', 'in:Present,Remote,Late,HalfDay,Absent'],
            'reason' => ['required', 'string', 'max:300'],
            'supportingDocumentUrl' => ['sometimes', 'nullable', 'string', 'max:300'],
        ]);
        $employeeId = $this->ensureCurrentEmployee($request->user());
        if ($employeeId === null) {
            return response()->json(['message' => 'User email claim is missing.'], 401);
        }
        $correction = $this->attendance->createCorrection($employeeId, $data);
        $this->audit($request, 'attendance.correction_requested', $correction, null, [
            'date' => $correction->date->toDateString(),
            'reason' => $correction->reason,
        ]);

        return response()->json($this->correctionData($correction->load('employee.department')));
    }

    public function reviewCorrection(Request $request, int $id): JsonResponse
    {
        $data = $request->validate([
            'status' => ['required', 'in:Pending,Approved,Rejected'],
            'reviewerComment' => ['sometimes', 'nullable', 'string', 'max:240'],
        ]);
        $result = $this->attendance->reviewCorrection($id, $data, $request->user());
        if (isset($result['error'])) {
            return response()->json(['message' => $result['error']], $result['status']);
        }
        if ($result['correction'] === null) {
            return response()->json(status: 404);
        }

        $correction = $result['correction'];
        $this->audit($request, 'attendance.correction_'.Str::lower($correction->status), $correction, [
            'status' => 'Pending',
        ], [
            'status' => $correction->status,
            'reviewerComment' => $correction->reviewer_comment,
        ]);

        return response()->json($this->correctionData($correction));
    }

    private function attendanceResult(array $result): JsonResponse
    {
        if (isset($result['error'])) {
            return response()->json(['message' => $result['error']], $result['status']);
        }

        return response()->json($this->recordData($result['record'], true));
    }

    private function validateCheckInOut(Request $request): array
    {
        return $request->validate([
            'method' => ['sometimes', 'in:Web,GPS,Remote,Manual'],
            'officeLocationId' => ['sometimes', 'nullable', 'integer', 'min:1'],
            'latitude' => ['sometimes', 'nullable', 'numeric', 'between:-90,90'],
            'longitude' => ['sometimes', 'nullable', 'numeric', 'between:-180,180'],
            'accuracyMeters' => ['sometimes', 'nullable', 'numeric', 'min:0'],
            'permissionDenied' => ['sometimes', 'boolean'],
            'notes' => ['sometimes', 'nullable', 'string', 'max:200'],
        ]);
    }

    private function validateOffice(Request $request): array
    {
        return $request->validate([
            'name' => ['required', 'string', 'max:100'],
            'address' => ['sometimes', 'nullable', 'string', 'max:240'],
            'latitude' => ['required', 'numeric', 'between:-90,90'],
            'longitude' => ['required', 'numeric', 'between:-180,180'],
            'geofenceRadiusMeters' => ['sometimes', 'integer', 'between:10,10000'],
            'maxAccuracyMeters' => ['sometimes', 'integer', 'between:5,1000'],
            'allowWebAttendance' => ['sometimes', 'boolean'],
            'allowGpsAttendance' => ['sometimes', 'boolean'],
            'allowRemoteAttendance' => ['sometimes', 'boolean'],
            'isActive' => ['sometimes', 'boolean'],
        ]);
    }

    private function validateShift(Request $request): array
    {
        return $request->validate([
            'name' => ['required', 'string', 'max:80'],
            'code' => ['required', 'string', 'max:20'],
            'startTime' => ['required', 'string', 'size:5'],
            'endTime' => ['required', 'string', 'size:5'],
            'isOvernight' => ['sometimes', 'boolean'],
            'isFlexible' => ['sometimes', 'boolean'],
            'gracePeriodMinutes' => ['sometimes', 'integer', 'between:0,180'],
            'halfDayHoursThreshold' => ['sometimes', 'numeric', 'between:1,12'],
            'fullDayHours' => ['sometimes', 'numeric', 'between:1,16'],
            'departmentId' => ['sometimes', 'nullable', 'integer', 'exists:departments,id'],
            'teamName' => ['sometimes', 'nullable', 'string', 'max:80'],
            'isDefault' => ['sometimes', 'boolean'],
            'isActive' => ['sometimes', 'boolean'],
        ]);
    }

    private function rangeIsInvalid(array $filters): bool
    {
        return isset($filters['startDate'], $filters['endDate'])
            && $filters['startDate'] > $filters['endDate'];
    }

    private function recordData(AttendanceRecord $record, bool $includeGps): array
    {
        $employee = $record->employee;
        $location = fn (?array $snapshot): ?array => $snapshot === null
            ? null
            : $this->locationData($snapshot, $includeGps || (int) $record->employee_id === $this->attendance->ownEmployeeId(request()->user()));

        return [
            'id' => $record->id,
            'employeeId' => $record->employee_id,
            'date' => $record->date?->toDateString(),
            'checkInTime' => $record->check_in_time,
            'checkOutTime' => $record->check_out_time,
            'checkInUtc' => $this->utcIso($record->check_in_utc),
            'checkOutUtc' => $this->utcIso($record->check_out_utc),
            'timezone' => $record->timezone,
            'method' => $record->method,
            'shiftId' => $record->shift_id,
            'shiftName' => $record->shift_name,
            'breaks' => array_map(fn (array $break): array => [
                'label' => $break['label'] ?? 'Break',
                'startUtc' => $this->utcIso($break['startUtc'] ?? null),
                'endUtc' => $this->utcIso($break['endUtc'] ?? null),
                'durationMinutes' => (int) ($break['durationMinutes'] ?? 0),
            ], $record->breaks ?? []),
            'totalBreakMinutes' => (int) $record->total_break_minutes,
            'workedMinutes' => (int) $record->worked_minutes,
            'overtimeMinutes' => (int) $record->overtime_minutes,
            'isLate' => (bool) $record->is_late,
            'lateByMinutes' => (int) $record->late_by_minutes,
            'earlyDepartureMinutes' => (int) $record->early_departure_minutes,
            'checkInLocation' => $location($record->check_in_location),
            'checkOutLocation' => $location($record->check_out_location),
            'status' => $record->status,
            'notes' => $record->notes ?? '',
            'employeeName' => $employee === null ? 'Unknown Employee' : trim($employee->first_name.' '.$employee->last_name),
            'employeeCode' => $employee?->employee_code ?? '',
            'departmentName' => $employee?->department?->name ?? 'Unassigned',
        ];
    }

    private function locationData(array $snapshot, bool $includeGps): array
    {
        if (! $includeGps) {
            unset($snapshot['latitude'], $snapshot['longitude']);
        }

        return [
            'latitude' => $snapshot['latitude'] ?? null,
            'longitude' => $snapshot['longitude'] ?? null,
            'accuracyMeters' => $snapshot['accuracyMeters'] ?? null,
            'distanceMeters' => $snapshot['distanceMeters'] ?? null,
            'officeLocationId' => $snapshot['officeLocationId'] ?? null,
            'officeName' => $snapshot['officeName'] ?? null,
            'verificationStatus' => $snapshot['verificationStatus'] ?? 'NotRequired',
            'verifiedAtUtc' => $this->utcIso($snapshot['verifiedAtUtc'] ?? null),
            'failureReason' => $snapshot['failureReason'] ?? null,
        ];
    }

    private function correctionData(AttendanceCorrection $correction): array
    {
        $employee = $correction->employee;

        return [
            'id' => $correction->id,
            'employeeId' => $correction->employee_id,
            'attendanceRecordId' => $correction->attendance_record_id,
            'date' => $correction->date?->toDateString(),
            'requestedCheckInTime' => $correction->requested_check_in_time,
            'requestedCheckOutTime' => $correction->requested_check_out_time,
            'requestedStatus' => $correction->requested_status,
            'reason' => $correction->reason,
            'supportingDocumentUrl' => $correction->supporting_document_url,
            'status' => $correction->status,
            'reviewedByUserId' => $correction->reviewed_by_user_id,
            'reviewedByName' => $correction->reviewed_by_name,
            'reviewerComment' => $correction->reviewer_comment,
            'reviewedAtUtc' => $this->utcIso($correction->reviewed_at_utc),
            'createdAtUtc' => $this->utcIso($correction->created_at),
            'employeeName' => $employee === null ? 'Unknown' : trim($employee->first_name.' '.$employee->last_name),
            'employeeCode' => $employee?->employee_code ?? '',
            'departmentName' => $employee?->department?->name ?? 'Unassigned',
        ];
    }

    private function officeData(OfficeLocation $office): array
    {
        return [
            'id' => $office->id,
            'name' => $office->name,
            'address' => $office->address ?? '',
            'latitude' => (float) $office->latitude,
            'longitude' => (float) $office->longitude,
            'geofenceRadiusMeters' => (int) $office->geofence_radius_meters,
            'maxAccuracyMeters' => (int) $office->max_accuracy_meters,
            'allowWebAttendance' => (bool) $office->allow_web_attendance,
            'allowGpsAttendance' => (bool) $office->allow_gps_attendance,
            'allowRemoteAttendance' => (bool) $office->allow_remote_attendance,
            'isActive' => (bool) $office->is_active,
        ];
    }

    private function shiftData(ShiftDefinition $shift): array
    {
        return [
            'id' => $shift->id,
            'name' => $shift->name,
            'code' => $shift->code,
            'startTime' => $shift->start_time,
            'endTime' => $shift->end_time,
            'isOvernight' => (bool) $shift->is_overnight,
            'isFlexible' => (bool) $shift->is_flexible,
            'gracePeriodMinutes' => (int) $shift->grace_period_minutes,
            'halfDayHoursThreshold' => (float) $shift->half_day_hours_threshold,
            'fullDayHours' => (float) $shift->full_day_hours,
            'departmentId' => $shift->department_id,
            'teamName' => $shift->team_name ?? '',
            'isDefault' => (bool) $shift->is_default,
            'isActive' => (bool) $shift->is_active,
        ];
    }

    private function ensureCurrentEmployee(User $user): ?int
    {
        return $this->attendance->ensureEmployee($user)?->id;
    }

    private function canManageAttendance(User $user): bool
    {
        if ($user->role === 'SuperAdmin') {
            return true;
        }

        return DB::table('roles')
            ->join('permission_role', 'roles.id', '=', 'permission_role.role_id')
            ->join('permissions', 'permissions.id', '=', 'permission_role.permission_id')
            ->where('roles.code', $user->role)
            ->where('permissions.key', 'attendance.manage')
            ->exists();
    }

    private function audit(
        Request $request,
        string $action,
        AttendanceRecord|AttendanceCorrection|null $entity,
        ?array $before,
        ?array $after,
        ?string $entityId = null,
    ): void {
        $user = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $user?->id,
            'actor_email' => $user?->email ?? 'system',
            'actor_role' => $user?->role ?? 'unknown',
            'action' => $action,
            'module' => 'Attendance',
            'entity_type' => $entity instanceof AttendanceCorrection ? 'AttendanceCorrection' : 'AttendanceRecord',
            'entity_id' => $entityId ?? ($entity === null ? null : (string) $entity->id),
            'before_json' => $before === null ? null : json_encode($before, JSON_THROW_ON_ERROR),
            'after_json' => $after === null ? null : json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'timestamp_utc' => Carbon::now('UTC'),
        ]);
    }

    private function csvEscape(string $value): string
    {
        return strpbrk($value, ",\"\r\n") === false
            ? $value
            : '"'.str_replace('"', '""', $value).'"';
    }

    private function utcIso(mixed $value): ?string
    {
        if ($value === null || $value === '') {
            return null;
        }

        return Carbon::parse($value)->utc()->toISOString();
    }
}
