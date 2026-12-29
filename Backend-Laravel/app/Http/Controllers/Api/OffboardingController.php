<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\ApprovalActionRecord;
use App\Models\ApprovalInstance;
use App\Models\ApprovalWorkflow;
use App\Models\AuditLog;
use App\Models\Employee;
use App\Models\NotificationRecord;
use App\Models\OffboardingRecord;
use App\Models\OffboardingTask;
use App\Models\Role;
use App\Models\User;
use Illuminate\Database\Eloquent\Builder;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

class OffboardingController extends Controller
{
    private const STATUSES = ['Draft', 'PendingApproval', 'Approved', 'InProgress', 'ClearancePending', 'Rejected', 'Completed', 'Cancelled'];
    private const TYPES = ['Resignation', 'Termination', 'Retirement', 'ContractEnd'];
    private const TASK_CATEGORIES = ['IT', 'Finance', 'HR', 'Documents', 'Manager'];
    private const TASK_STATUSES = ['Pending', 'InProgress', 'Completed'];
    private const SETTLEMENT_STATUSES = ['Pending', 'Calculated', 'Approved', 'Paid'];

    public function overview(Request $request): JsonResponse
    {
        $filters = $this->filters($request);
        $actor = $this->actor($request->user());
        $items = $this->records($actor, $filters);

        return response()->json(['summary' => $this->buildSummary($this->records($actor, [])), 'items' => $items]);
    }

    public function summary(Request $request): JsonResponse
    {
        return response()->json($this->buildSummary($this->records($this->actor($request->user()), [])));
    }

    public function index(Request $request): JsonResponse
    {
        return response()->json($this->records($this->actor($request->user()), $this->filters($request)));
    }

    public function show(Request $request, int $id): JsonResponse
    {
        $record = OffboardingRecord::query()->with('tasks')->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $this->canAccess($record, $actor)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $recordData = $this->recordToApi($record, $actor['canManage'] || $this->hasPermission($actor['user'], 'payroll.view'));
        $instance = $record->approval_instance_id ? ApprovalInstance::query()->with('actions')->find($record->approval_instance_id) : null;

        return response()->json([
            'record' => $recordData,
            'tasks' => $record->tasks->sortBy([['category', 'asc'], ['id', 'asc']])->values()->map(fn (OffboardingTask $task): array => $this->taskToApi($task)),
            'approvalInstance' => $instance ? $this->approvalToApi($instance) : null,
            'approvalActions' => $instance?->actions->map(fn (ApprovalActionRecord $action): array => $this->approvalActionToApi($action)) ?? [],
        ]);
    }

    public function store(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'employeeId' => ['sometimes', 'nullable', 'integer', 'exists:employees,id'],
            'type' => ['required', 'string', 'in:'.implode(',', self::TYPES)],
            'resignationDate' => ['required', 'date'],
            'lastWorkingDay' => ['required', 'date'],
            'noticePeriodDays' => ['sometimes', 'integer', 'min:0', 'max:3650'],
            'reason' => ['required', 'string', 'max:500'],
            'notes' => ['sometimes', 'string', 'max:500'],
            'seedDefaultClearance' => ['sometimes', 'boolean'],
        ]);
        $actor = $this->actor($request->user());
        $employeeId = $validated['employeeId'] ?? $actor['employeeId'];
        if ($employeeId === null) {
            return response()->json(['message' => 'A valid employee profile is required to create an offboarding record.'], 400);
        }
        if (! $actor['canManage'] && ((int) $employeeId !== (int) $actor['employeeId'] || $validated['type'] !== 'Resignation')) {
            return response()->json(['message' => 'Employees may only submit Resignation requests for themselves.'], 403);
        }
        if ($validated['lastWorkingDay'] < $validated['resignationDate']) {
            return response()->json(['message' => 'Last working day cannot be earlier than the resignation date.'], 400);
        }
        $exists = OffboardingRecord::query()->where('employee_id', $employeeId)
            ->whereNotIn('status', ['Rejected', 'Cancelled', 'Completed'])->exists();
        if ($exists) {
            return response()->json(['message' => 'An active offboarding record already exists for this employee.'], 409);
        }
        $record = DB::transaction(function () use ($validated, $employeeId, $request): OffboardingRecord {
            $record = OffboardingRecord::query()->create([
                'employee_id' => $employeeId,
                'type' => $validated['type'],
                'resignation_date' => $validated['resignationDate'],
                'last_working_day' => $validated['lastWorkingDay'],
                'notice_period_days' => $validated['noticePeriodDays'] ?? 30,
                'reason' => trim($validated['reason']),
                'notes' => trim($validated['notes'] ?? ''),
                'status' => 'Draft',
                'clearance_percent' => 0,
                'settlement_status' => 'Pending',
                'final_settlement_amount' => 0,
                'account_deactivated' => false,
                'created_by_user_id' => $request->user()->id,
                'created_at_utc' => now()->utc(),
                'updated_at_utc' => now()->utc(),
            ]);
            if ($validated['seedDefaultClearance'] ?? true) {
                foreach ($this->defaultTasks($record) as $task) {
                    $record->tasks()->create($task);
                }
                $this->recalculateClearance($record);
                $record->refresh();
            }

            return $record;
        });
        $this->audit($request, 'offboarding.created', $record, [
            'employeeId' => $record->employee_id, 'type' => $record->type, 'lastWorkingDay' => $record->last_working_day,
        ]);

        return response()->json($this->recordToApi($record, true), 201);
    }

    public function update(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'lastWorkingDay' => ['required', 'date'],
            'noticePeriodDays' => ['required', 'integer', 'min:0', 'max:3650'],
            'reason' => ['required', 'string', 'max:500'],
            'notes' => ['sometimes', 'string', 'max:500'],
            'settlementStatus' => ['sometimes', 'string', 'in:'.implode(',', self::SETTLEMENT_STATUSES)],
            'finalSettlementAmount' => ['sometimes', 'numeric', 'between:0,100000000'],
        ]);
        $record = OffboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Offboarding record not found.'], 404);
        }
        if (in_array($record->status, ['Completed', 'Cancelled'], true)) {
            return response()->json(['message' => "Cannot edit an offboarding record in '{$record->status}' status."], 409);
        }
        if ($validated['lastWorkingDay'] < $record->resignation_date->toDateString()) {
            return response()->json(['message' => 'Last working day cannot be earlier than the resignation date.'], 400);
        }
        $record->update([
            'last_working_day' => $validated['lastWorkingDay'],
            'notice_period_days' => $validated['noticePeriodDays'],
            'reason' => trim($validated['reason']),
            'notes' => trim($validated['notes'] ?? ''),
            'settlement_status' => $validated['settlementStatus'] ?? $record->settlement_status,
            'final_settlement_amount' => $validated['finalSettlementAmount'] ?? $record->final_settlement_amount,
            'updated_at_utc' => now()->utc(),
        ]);
        $this->audit($request, 'offboarding.updated', $record, [
            'lastWorkingDay' => $record->last_working_day, 'settlementStatus' => $record->settlement_status,
        ]);

        return response()->json($this->recordToApi($record->refresh(), true));
    }

    public function submitApproval(Request $request, int $id): JsonResponse
    {
        $record = OffboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Offboarding record not found.'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $actor['canManage'] && (int) $actor['employeeId'] !== (int) $record->employee_id) {
            return response()->json(['message' => 'You are not authorized to submit this offboarding record.'], 403);
        }
        if (! in_array($record->status, ['Draft', 'Rejected'], true)) {
            return response()->json(['message' => "Only Draft or Rejected records can be submitted for approval (current: {$record->status})."], 409);
        }
        $employee = Employee::query()->find($record->employee_id);
        $instanceId = $this->startApproval($record, $request->user(), $employee?->department_id);
        $record->update([
            'status' => 'PendingApproval',
            'approval_instance_id' => $instanceId,
            'rejection_reason' => null,
            'updated_at_utc' => now()->utc(),
        ]);
        $this->audit($request, 'offboarding.submitted_for_approval', $record, ['approvalInstanceId' => $instanceId]);
        $this->notifyEmployee($employee?->manager_id, 'Offboarding Approval Needed', 'A resignation request has been submitted for review.', $record->id);

        return response()->json($this->recordToApi($record->refresh(), true));
    }

    public function review(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'action' => ['required', 'string', 'in:Approved,Rejected'],
            'comment' => ['sometimes', 'nullable', 'string', 'max:240'],
        ]);
        $record = OffboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Offboarding record not found.'], 404);
        }
        $actor = $this->actor($request->user());
        if ((int) $actor['employeeId'] === (int) $record->employee_id) {
            return response()->json(['message' => 'You cannot approve or reject your own offboarding request.'], 403);
        }
        if ($record->status !== 'PendingApproval') {
            return response()->json(['message' => "Only PendingApproval records can be reviewed (current: {$record->status})."], 409);
        }
        if ($record->approval_instance_id !== null) {
            $workflowResult = $this->workflowAction($request, $record->approval_instance_id, $validated['action'], $validated['comment'] ?? null);
            if ($workflowResult instanceof JsonResponse) {
                return $workflowResult;
            }
            if ($workflowResult->status === 'Pending') {
                return response()->json($this->recordToApi($record, true));
            }
        }
        $record->update([
            'status' => $validated['action'] === 'Approved' ? 'ClearancePending' : 'Rejected',
            'approved_at_utc' => $validated['action'] === 'Approved' ? now()->utc() : $record->approved_at_utc,
            'rejection_reason' => $validated['action'] === 'Rejected' ? trim($validated['comment'] ?? '') : null,
            'updated_at_utc' => now()->utc(),
        ]);
        $record->refresh();
        $this->audit($request, 'offboarding.'.strtolower($validated['action']), $record, [
            'status' => $record->status, 'comment' => $validated['comment'] ?? null,
        ]);
        $this->notifyEmployee($record->employee_id, 'Offboarding Request Updated', "Your offboarding request status is now {$record->status}.", $record->id);

        return response()->json($this->recordToApi($record, true));
    }

    public function addTask(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'title' => ['required', 'string', 'max:120'],
            'description' => ['sometimes', 'string', 'max:300'],
            'category' => ['sometimes', 'string', 'in:'.implode(',', self::TASK_CATEGORIES)],
            'assignedToEmployeeId' => ['sometimes', 'nullable', 'integer', 'exists:employees,id'],
            'dueDate' => ['sometimes', 'nullable', 'date'],
            'isRequired' => ['sometimes', 'boolean'],
        ]);
        $record = OffboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Offboarding record not found.'], 404);
        }
        if (in_array($record->status, ['Completed', 'Cancelled'], true)) {
            return response()->json(['message' => "Cannot add tasks to a {$record->status} offboarding record."], 409);
        }
        $task = $record->tasks()->create([
            'title' => trim($validated['title']),
            'description' => trim($validated['description'] ?? ''),
            'category' => $validated['category'] ?? 'HR',
            'assigned_to_employee_id' => $validated['assignedToEmployeeId'] ?? null,
            'assigned_to_name' => $this->employeeName($validated['assignedToEmployeeId'] ?? null),
            'due_date' => $validated['dueDate'] ?? $record->last_working_day->toDateString(),
            'status' => 'Pending',
            'is_required' => $validated['isRequired'] ?? true,
            'created_at_utc' => now()->utc(),
        ]);
        $percent = $this->recalculateClearance($record);
        $this->audit($request, 'offboarding.task_added', $record, ['taskId' => $task->id, 'title' => $task->title]);

        return response()->json(['task' => $this->taskToApi($task), 'clearancePercent' => $percent]);
    }

    public function updateTaskStatus(Request $request, int $id, int $taskId): JsonResponse
    {
        $validated = $request->validate([
            'status' => ['required', 'string', 'in:'.implode(',', self::TASK_STATUSES)],
            'completionNotes' => ['sometimes', 'nullable', 'string', 'max:300'],
        ]);
        $record = OffboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Offboarding record not found.'], 404);
        }
        if (in_array($record->status, ['Completed', 'Cancelled'], true)) {
            return response()->json(['message' => "Cannot modify tasks for a {$record->status} offboarding record."], 409);
        }
        $task = $record->tasks()->find($taskId);
        if ($task === null) {
            return response()->json(['message' => 'Offboarding task not found.'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $actor['canManage'] && ! $actor['canClearance']
            && ($task->assigned_to_employee_id === null || ! in_array((int) $task->assigned_to_employee_id, $actor['scope'], true))) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $task->update([
            'status' => $validated['status'],
            'completion_notes' => isset($validated['completionNotes']) ? trim($validated['completionNotes']) : null,
            'completed_at_utc' => $validated['status'] === 'Completed' ? now()->utc() : null,
            'completed_by_user_id' => $validated['status'] === 'Completed' ? $request->user()->id : null,
        ]);
        $percent = $this->recalculateClearance($record);
        $this->audit($request, 'offboarding.task_updated', $record, ['taskId' => $task->id, 'status' => $task->status]);

        return response()->json(['task' => $this->taskToApi($task->refresh()), 'clearancePercent' => $percent]);
    }

    public function saveExitInterview(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'overallExperienceRating' => ['required', 'integer', 'between:1,5'],
            'reasonForLeaving' => ['required', 'string', 'max:500'],
            'likesAboutCompany' => ['required', 'string', 'max:500'],
            'areasForImprovement' => ['required', 'string', 'max:500'],
            'wouldRecommendCompany' => ['required', 'boolean'],
            'eligibleForRehire' => ['required', 'boolean'],
        ]);
        $record = OffboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Offboarding record not found.'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $actor['canManage'] && (int) $actor['employeeId'] !== (int) $record->employee_id) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $record->update([
            'exit_interview' => [
                'overallExperienceRating' => $validated['overallExperienceRating'],
                'reasonForLeaving' => trim($validated['reasonForLeaving']),
                'likesAboutCompany' => trim($validated['likesAboutCompany']),
                'areasForImprovement' => trim($validated['areasForImprovement']),
                'wouldRecommendCompany' => $validated['wouldRecommendCompany'],
                'eligibleForRehire' => $validated['eligibleForRehire'],
                'recordedAtUtc' => now()->utc()->toISOString(),
                'recordedByUserId' => $request->user()->id,
            ],
            'updated_at_utc' => now()->utc(),
        ]);
        $this->audit($request, 'offboarding.exit_interview_saved', $record, [
            'overallExperienceRating' => $validated['overallExperienceRating'],
            'eligibleForRehire' => $validated['eligibleForRehire'],
        ]);

        return response()->json($this->recordToApi($record->refresh(), true));
    }

    public function complete(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'finalSettlementStatus' => ['sometimes', 'nullable', 'string', 'in:'.implode(',', self::SETTLEMENT_STATUSES)],
            'finalSettlementAmount' => ['sometimes', 'nullable', 'numeric', 'between:0,100000000'],
            'deactivateAccount' => ['sometimes', 'boolean'],
        ]);
        $record = OffboardingRecord::query()->with('tasks')->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Offboarding record not found.'], 404);
        }
        if ($record->status === 'Completed') {
            return response()->json(['record' => $this->recordToApi($record, true), 'accountDeactivatedNow' => false]);
        }
        if (! in_array($record->status, ['InProgress', 'ClearancePending'], true)) {
            return response()->json(['message' => "Offboarding must be approved and in clearance before completion (current: {$record->status})."], 409);
        }
        $incomplete = $record->tasks()->where('is_required', true)->where('status', '!=', 'Completed')->count();
        if ($incomplete > 0) {
            return response()->json(['message' => "Cannot complete offboarding: {$incomplete} required clearance task(s) are still incomplete."], 400);
        }
        $result = DB::transaction(function () use ($request, $record, $validated): array {
            $locked = OffboardingRecord::query()->lockForUpdate()->find($record->id);
            if ($locked->status === 'Completed') {
                return ['record' => $locked, 'deactivatedNow' => false];
            }
            if (! in_array($locked->status, ['InProgress', 'ClearancePending'], true)) {
                return ['error' => "Offboarding record was modified concurrently.", 'status' => 409];
            }
            $employee = Employee::query()->find($locked->employee_id);
            if ($employee === null) {
                return ['error' => 'Employee not found.', 'status' => 404];
            }
            $employee->update([
                'status' => $locked->type === 'Termination' ? 'Terminated' : 'Resigned',
                'resignation_date' => $locked->type === 'Termination' ? $employee->resignation_date : $locked->last_working_day,
                'termination_date' => $locked->type === 'Termination' ? $locked->last_working_day : $employee->termination_date,
                'exit_reason' => $locked->reason,
            ]);
            $deactivatedNow = false;
            $linkedUser = User::query()->where('employee_id', $employee->id)->orWhere('email', $employee->email)->first();
            if (($validated['deactivateAccount'] ?? true) && $linkedUser !== null && $linkedUser->is_active) {
                $linkedUser->update(['is_active' => false]);
                if (method_exists($linkedUser, 'tokens')) {
                    $linkedUser->tokens()->delete();
                }
                $deactivatedNow = true;
            }
            $locked->update([
                'status' => 'Completed',
                'clearance_percent' => 100,
                'settlement_status' => $validated['finalSettlementStatus'] ?? $locked->settlement_status,
                'final_settlement_amount' => $validated['finalSettlementAmount'] ?? $locked->final_settlement_amount,
                'account_deactivated' => $linkedUser !== null && ! $linkedUser->is_active,
                'account_deactivated_at_utc' => ($validated['deactivateAccount'] ?? true) ? now()->utc() : null,
                'completed_at_utc' => now()->utc(),
                'updated_at_utc' => now()->utc(),
            ]);

            return ['record' => $locked->fresh(), 'deactivatedNow' => $deactivatedNow];
        });
        if (isset($result['error'])) {
            return response()->json(['message' => $result['error']], $result['status']);
        }
        $record = $result['record'];
        $this->audit($request, 'offboarding.completed', $record, [
            'status' => $record->status,
            'accountDeactivated' => $record->account_deactivated,
            'accountDeactivatedNow' => $result['deactivatedNow'],
            'settlementStatus' => $record->settlement_status,
        ]);

        return response()->json([
            'record' => $this->recordToApi($record, true),
            'accountDeactivatedNow' => $result['deactivatedNow'],
        ]);
    }

    private function filters(Request $request): array
    {
        return $request->validate([
            'status' => ['sometimes', 'nullable', 'string', 'in:'.implode(',', self::STATUSES)],
            'search' => ['sometimes', 'nullable', 'string', 'max:100'],
        ]);
    }

    private function actor(?User $user): array
    {
        $permissions = Role::query()->with('permissions')->where('code', $user?->role)->first()?->permissions
            ->pluck('key')->all() ?? [];
        $employeeId = $user?->employee_id ?? Employee::query()->where('email', $user?->email)->value('id');
        $scope = $employeeId === null ? [] : Employee::query()->where('id', $employeeId)
            ->orWhere('manager_id', $employeeId)->orWhere('team_leader_id', $employeeId)
            ->pluck('id')->map(fn ($id): int => (int) $id)->all();

        return [
            'user' => $user,
            'employeeId' => $employeeId === null ? null : (int) $employeeId,
            'scope' => $scope,
            'canManage' => $user?->role === 'SuperAdmin' || in_array('offboarding.manage', $permissions, true),
            'canApprove' => $user?->role === 'SuperAdmin' || in_array('offboarding.approve', $permissions, true),
            'canClearance' => $user?->role === 'SuperAdmin' || in_array('offboarding.clearance', $permissions, true),
        ];
    }

    private function records(array $actor, array $filters): array
    {
        $query = OffboardingRecord::query()->with(['employee.department', 'tasks'])->orderByDesc('created_at_utc');
        if (! empty($filters['status'])) {
            $query->where('status', $filters['status']);
        }
        $records = $query->get()->filter(fn (OffboardingRecord $record): bool => $this->canAccess($record, $actor));
        if (! empty($filters['search'])) {
            $term = mb_strtolower(trim($filters['search']));
            $records = $records->filter(function (OffboardingRecord $record) use ($term): bool {
                $employee = $record->employee;
                $haystack = implode(' ', [
                    $employee?->first_name, $employee?->last_name, $employee?->employee_code,
                    $employee?->email, $employee?->department?->name,
                ]);

                return str_contains(mb_strtolower($haystack), $term);
            });
        }

        return $records->values()->map(fn (OffboardingRecord $record): array => $this->recordToApi(
            $record,
            $actor['canManage'] || $this->hasPermission($actor['user'], 'payroll.view'),
        ))->all();
    }

    private function buildSummary(array $items): array
    {
        $today = now()->startOfDay();
        $next30 = $today->copy()->addDays(30);
        $items = collect($items);

        return [
            'totalRecords' => $items->count(),
            'draftCount' => $items->where('status', 'Draft')->count(),
            'pendingApprovalCount' => $items->where('status', 'PendingApproval')->count(),
            'clearancePendingCount' => $items->whereIn('status', ['InProgress', 'ClearancePending'])->count(),
            'completedCount' => $items->where('status', 'Completed')->count(),
            'exitsNext30Days' => $items->filter(fn (array $item): bool => ! in_array($item['status'], ['Completed', 'Cancelled', 'Rejected'], true)
                && $item['lastWorkingDay'] >= $today->toDateString()
                && $item['lastWorkingDay'] <= $next30->toDateString())->count(),
            'averageClearancePercent' => $items->isEmpty() ? 0 : (int) round($items->avg('clearancePercent')),
        ];
    }

    private function canAccess(OffboardingRecord $record, array $actor): bool
    {
        if ($actor['canManage']) {
            return true;
        }
        if (in_array((int) $record->employee_id, $actor['scope'], true)) {
            return true;
        }
        if ($actor['canClearance']) {
            return $record->tasks()->where(fn (Builder $query) => $query->whereNull('assigned_to_employee_id')
                ->orWhereIn('assigned_to_employee_id', $actor['scope']))->exists();
        }

        return $actor['scope'] !== [] && $record->tasks()
            ->whereIn('assigned_to_employee_id', $actor['scope'])->exists();
    }

    private function defaultTasks(OffboardingRecord $record): array
    {
        return [
            [
                'title' => 'IT clearance: return laptop, badge & revoke access',
                'description' => 'Collect company hardware and disable email/SSO accounts on last working day.',
                'category' => 'IT',
                'due_date' => $record->last_working_day->toDateString(),
                'status' => 'Pending',
                'is_required' => true,
                'created_at_utc' => now()->utc(),
            ],
            [
                'title' => 'Finance clearance: settle expenses, advances & final pay',
                'description' => 'Verify no pending reimbursements, loans, or corporate card balances.',
                'category' => 'Finance',
                'due_date' => $record->last_working_day->toDateString(),
                'status' => 'Pending',
                'is_required' => true,
                'created_at_utc' => now()->utc(),
            ],
            [
                'title' => 'Manager handover & knowledge transfer',
                'description' => 'Complete documentation handover and reassign active responsibilities.',
                'category' => 'Manager',
                'assigned_to_employee_id' => Employee::query()->whereKey($record->employee_id)->value('manager_id'),
                'assigned_to_name' => $this->employeeName(Employee::query()->whereKey($record->employee_id)->value('manager_id')),
                'due_date' => $record->last_working_day->copy()->subDays(2)->toDateString(),
                'status' => 'Pending',
                'is_required' => true,
                'created_at_utc' => now()->utc(),
            ],
            [
                'title' => 'Exit documents & NDA/relieving letter acknowledgement',
                'description' => 'Prepare experience letter and verify signed confidentiality acknowledgment.',
                'category' => 'Documents',
                'due_date' => $record->last_working_day->toDateString(),
                'status' => 'Pending',
                'is_required' => true,
                'created_at_utc' => now()->utc(),
            ],
            [
                'title' => 'Conduct HR exit interview',
                'description' => 'Record employee feedback and rehire eligibility.',
                'category' => 'HR',
                'due_date' => $record->last_working_day->copy()->subDays(1)->toDateString(),
                'status' => 'Pending',
                'is_required' => false,
                'created_at_utc' => now()->utc(),
            ],
        ];
    }

    private function recalculateClearance(OffboardingRecord $record): int
    {
        $total = $record->tasks()->count();
        $completed = $record->tasks()->where('status', 'Completed')->count();
        $percent = $total === 0 ? 0 : (int) round($completed * 100 / $total);
        $record->update(['clearance_percent' => $percent, 'updated_at_utc' => now()->utc()]);

        return $percent;
    }

    private function startApproval(OffboardingRecord $record, User $actor, ?int $departmentId): ?int
    {
        $workflow = ApprovalWorkflow::query()->with('steps')->where('module', 'Offboarding')->where('is_active', true)
            ->where(fn (Builder $query) => $query->where('department_id', $departmentId)->orWhereNull('department_id'))
            ->orderByDesc('department_id')->first();
        if ($workflow === null || $workflow->steps->isEmpty()) {
            return null;
        }
        $snapshots = $workflow->steps->map(fn ($step): array => [
            'stepOrder' => $step->step_order,
            'name' => $step->name,
            'approverType' => $step->approver_type,
            'approverRole' => $step->approver_role,
            'approverUserId' => $step->approver_user_id,
            'isParallel' => $step->is_parallel,
            'isRequired' => $step->is_required,
            'stepStatus' => 'Pending',
            'approvedByUserIds' => [],
            'completedAtUtc' => null,
        ])->all();

        return ApprovalInstance::query()->create([
            'workflow_id' => $workflow->id,
            'workflow_name_snapshot' => $workflow->name,
            'module' => 'Offboarding',
            'entity_type' => 'OffboardingRecord',
            'entity_id' => $record->id,
            'requester_employee_id' => $record->employee_id,
            'requester_user_id' => $actor->id,
            'current_step_order' => min(array_column($snapshots, 'stepOrder')),
            'status' => 'Pending',
            'step_snapshots' => $snapshots,
        ])->id;
    }

    private function workflowAction(Request $request, int $instanceId, string $action, ?string $comment): ApprovalInstance|JsonResponse
    {
        $actor = $request->user();
        return DB::transaction(function () use ($request, $instanceId, $action, $comment, $actor): ApprovalInstance|JsonResponse {
            $instance = ApprovalInstance::query()->lockForUpdate()->find($instanceId);
            if ($instance === null) {
                return response()->json(['message' => 'Approval instance not found.'], 404);
            }
            if ($instance->status !== 'Pending') {
                return response()->json(['message' => "Approval instance is already {$instance->status}."], 409);
            }
            $snapshots = $instance->step_snapshots ?? [];
            $index = collect($snapshots)->search(fn (array $step): bool => (int) $step['stepOrder'] === $instance->current_step_order);
            if ($index === false) {
                return response()->json(['message' => 'No active workflow step found.'], 400);
            }
            $current = $snapshots[$index];
            if (in_array($actor->id, $current['approvedByUserIds'] ?? [], true)) {
                return response()->json(['message' => 'You have already acted on this approval step.'], 409);
            }
            $roleAllowed = ($current['approverType'] ?? '') === 'Role'
                && strcasecmp((string) ($current['approverRole'] ?? ''), $actor->role) === 0;
            $userAllowed = ($current['approverType'] ?? '') === 'SpecificUser'
                && (int) ($current['approverUserId'] ?? 0) === $actor->id;
            if (! in_array($actor->role, ['SuperAdmin', 'HR'], true) && ! $roleAllowed && ! $userAllowed) {
                $required = $current['approverRole'] ?? $current['approverType'] ?? 'approver';

                return response()->json(['message' => "Current step '{$current['name']}' requires {$required} approval."], 403);
            }
            $actedStepOrder = $instance->current_step_order;
            $now = now()->utc();
            $nextOrder = $actedStepOrder;
            $nextStatus = 'Pending';
            $current['stepStatus'] = $action;
            $current['completedAtUtc'] = $now->toISOString();
            if ($action === 'Approved') {
                $current['approvedByUserIds'][] = $actor->id;
                $snapshots[$index] = $current;
                $next = collect($snapshots)->filter(
                    fn (array $step): bool => (int) $step['stepOrder'] > $actedStepOrder
                        && ($step['stepStatus'] ?? 'Pending') === 'Pending',
                )->sortBy('stepOrder')->first();
                if ($next === null) {
                    $nextStatus = 'Approved';
                } else {
                    $nextOrder = (int) $next['stepOrder'];
                }
            } else {
                $snapshots[$index] = $current;
                $nextStatus = 'Rejected';
            }
            $instance->update([
                'status' => $nextStatus,
                'current_step_order' => $nextOrder,
                'step_snapshots' => $snapshots,
                'completed_at_utc' => $nextStatus === 'Pending' ? null : $now,
            ]);
            $instance->actions()->create([
                'step_order' => $actedStepOrder,
                'action' => $action,
                'actor_user_id' => $actor->id,
                'actor_email' => $actor->email,
                'actor_role' => $actor->role,
                'comment' => $comment === null ? null : trim($comment),
                'timestamp_utc' => $now,
            ]);
            $this->audit($request, 'workflow.'.strtolower($action), $instance, [
                'status' => $nextStatus, 'currentStepOrder' => $nextOrder, 'comment' => $comment,
            ]);

            return $instance->fresh();
        });
    }

    private function recordToApi(OffboardingRecord $record, bool $canViewSettlement): array
    {
        $employee = $record->employee ?? Employee::query()->with('department')->find($record->employee_id);
        $taskCount = $record->relationLoaded('tasks') ? $record->tasks->count() : $record->tasks()->count();
        $completedCount = $record->relationLoaded('tasks')
            ? $record->tasks->where('status', 'Completed')->count()
            : $record->tasks()->where('status', 'Completed')->count();

        return [
            'id' => $record->id,
            'employeeId' => $record->employee_id,
            'employeeCode' => $employee?->employee_code ?? '',
            'employeeName' => $employee ? trim($employee->first_name.' '.$employee->last_name) : '',
            'employeeEmail' => $employee?->email ?? '',
            'departmentName' => $employee?->department?->name ?? '',
            'jobTitle' => $employee?->job_title ?? '',
            'managerName' => $this->employeeName($employee?->manager_id),
            'type' => $record->type,
            'resignationDate' => $record->resignation_date?->toDateString(),
            'lastWorkingDay' => $record->last_working_day?->toDateString(),
            'noticePeriodDays' => $record->notice_period_days,
            'reason' => $record->reason,
            'notes' => $record->notes,
            'status' => $record->status,
            'clearancePercent' => $record->clearance_percent,
            'totalTasks' => $taskCount,
            'completedTasks' => $completedCount,
            'settlementStatus' => $record->settlement_status,
            'finalSettlementAmount' => $canViewSettlement ? (float) $record->final_settlement_amount : 0,
            'accountDeactivated' => $record->account_deactivated,
            'accountDeactivatedAtUtc' => $record->account_deactivated_at_utc?->toISOString(),
            'approvalInstanceId' => $record->approval_instance_id,
            'exitInterview' => $record->exit_interview,
            'rejectionReason' => $record->rejection_reason,
            'createdByUserId' => $record->created_by_user_id,
            'createdAtUtc' => $record->created_at_utc?->toISOString(),
            'updatedAtUtc' => $record->updated_at_utc?->toISOString(),
            'approvedAtUtc' => $record->approved_at_utc?->toISOString(),
            'completedAtUtc' => $record->completed_at_utc?->toISOString(),
        ];
    }

    private function taskToApi(OffboardingTask $task): array
    {
        return [
            'id' => $task->id,
            'offboardingId' => $task->offboarding_id,
            'title' => $task->title,
            'description' => $task->description,
            'category' => $task->category,
            'assignedToEmployeeId' => $task->assigned_to_employee_id,
            'assignedToName' => $task->assigned_to_name,
            'dueDate' => $task->due_date?->toDateString(),
            'status' => $task->status,
            'isRequired' => $task->is_required,
            'completionNotes' => $task->completion_notes,
            'completedAtUtc' => $task->completed_at_utc?->toISOString(),
            'completedByUserId' => $task->completed_by_user_id,
            'createdAtUtc' => $task->created_at_utc?->toISOString(),
        ];
    }

    private function approvalToApi(ApprovalInstance $instance): array
    {
        return [
            'id' => $instance->id, 'workflowId' => $instance->workflow_id,
            'workflowNameSnapshot' => $instance->workflow_name_snapshot, 'module' => $instance->module,
            'entityType' => $instance->entity_type, 'entityId' => $instance->entity_id,
            'requesterEmployeeId' => $instance->requester_employee_id, 'requesterUserId' => $instance->requester_user_id,
            'currentStepOrder' => $instance->current_step_order, 'status' => $instance->status,
            'stepSnapshots' => $instance->step_snapshots, 'createdAtUtc' => $instance->created_at?->toISOString(),
            'completedAtUtc' => $instance->completed_at_utc?->toISOString(),
        ];
    }

    private function approvalActionToApi(ApprovalActionRecord $action): array
    {
        return [
            'id' => $action->id, 'instanceId' => $action->instance_id, 'stepOrder' => $action->step_order,
            'action' => $action->action, 'actorUserId' => $action->actor_user_id, 'actorEmail' => $action->actor_email,
            'actorRole' => $action->actor_role, 'comment' => $action->comment,
            'timestampUtc' => $action->timestamp_utc?->toISOString(),
        ];
    }

    private function employeeName(?int $employeeId): ?string
    {
        if ($employeeId === null) {
            return null;
        }
        $employee = Employee::query()->find($employeeId);

        return $employee === null ? null : trim($employee->first_name.' '.$employee->last_name);
    }

    private function hasPermission(?User $user, string $permission): bool
    {
        return $user?->role === 'SuperAdmin' || Role::query()->with('permissions')->where('code', $user?->role)
            ->first()?->permissions->contains('key', $permission) === true;
    }

    private function notifyEmployee(?int $employeeId, string $title, string $message, int $referenceId): void
    {
        if ($employeeId === null) {
            return;
        }
        $userId = User::query()->where('employee_id', $employeeId)->value('id');
        if ($userId !== null) {
            NotificationRecord::query()->create([
                'recipient_user_id' => $userId, 'title' => $title, 'message' => $message,
                'type' => 'Info', 'category' => 'Workflow', 'module' => 'Offboarding',
                'reference_id' => $referenceId, 'link_url' => '/offboarding/'.$referenceId,
                'is_read' => false, 'created_at_utc' => now()->utc(),
            ]);
        }
    }

    private function audit(Request $request, string $action, OffboardingRecord|ApprovalInstance $entity, array $after): void
    {
        $actor = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $actor->id, 'actor_email' => $actor->email, 'actor_role' => $actor->role,
            'action' => $action, 'module' => 'Offboarding',
            'entity_type' => $entity instanceof OffboardingRecord ? 'OffboardingRecord' : 'ApprovalInstance',
            'entity_id' => (string) $entity->id, 'after_json' => json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(), 'user_agent' => $request->userAgent(), 'timestamp_utc' => now()->utc(),
        ]);
    }
}
