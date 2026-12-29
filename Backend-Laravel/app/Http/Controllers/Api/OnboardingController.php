<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\ApprovalActionRecord;
use App\Models\ApprovalInstance;
use App\Models\ApprovalWorkflow;
use App\Models\AuditLog;
use App\Models\Department;
use App\Models\Designation;
use App\Models\DocumentMetadata;
use App\Models\Employee;
use App\Models\NotificationRecord;
use App\Models\OnboardingRecord;
use App\Models\OnboardingTask;
use App\Models\Role;
use App\Models\User;
use Illuminate\Database\Eloquent\Builder;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Carbon;
use Illuminate\Support\Facades\DB;

class OnboardingController extends Controller
{
    private const STATUSES = ['Draft', 'PendingApproval', 'Approved', 'InProgress', 'Rejected', 'Completed', 'Cancelled'];
    private const TASK_CATEGORIES = ['HR', 'IT', 'Documents', 'Manager', 'Orientation'];
    private const TASK_STATUSES = ['Pending', 'InProgress', 'Completed'];
    private const REVIEW_ACTIONS = ['Approved', 'Rejected'];

    public function overview(Request $request): JsonResponse
    {
        $validated = $this->filters($request);
        $actor = $this->actor($request->user());
        $items = $this->records($actor, $validated);

        return response()->json([
            'summary' => $this->buildSummary($this->records($actor, [])),
            'items' => $items,
        ]);
    }

    public function summary(Request $request): JsonResponse
    {
        $actor = $this->actor($request->user());

        return response()->json($this->buildSummary($this->records($actor, [])));
    }

    public function index(Request $request): JsonResponse
    {
        return response()->json($this->records($this->actor($request->user()), $this->filters($request)));
    }

    public function show(Request $request, int $id): JsonResponse
    {
        $record = OnboardingRecord::query()->with(['department', 'manager', 'tasks'])->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $this->canAccess($record, $actor)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $tasks = $record->tasks->sortBy([['category', 'asc'], ['id', 'asc']])->values();
        $documents = DocumentMetadata::query()->whereIn('id', $record->document_ids ?? [])->get()
            ->map(fn (DocumentMetadata $document): array => $this->documentToApi($document));
        $instance = $record->approval_instance_id ? ApprovalInstance::query()->with('actions')->find($record->approval_instance_id) : null;
        $canViewSalary = $actor['canManage'] || $this->hasPermission($actor['user'], 'employee.salary.view');
        $recordData = $this->recordToApi($record, $tasks->count(), $tasks->where('status', 'Completed')->count());
        if (! $canViewSalary) {
            $recordData['offeredSalary'] = 0;
        }

        return response()->json([
            'record' => $recordData,
            'tasks' => $tasks->map(fn (OnboardingTask $task): array => $this->taskToApi($task)),
            'documents' => $documents,
            'approvalInstance' => $instance ? $this->approvalToApi($instance) : null,
            'approvalActions' => $instance?->actions->map(fn (ApprovalActionRecord $action): array => $this->approvalActionToApi($action)) ?? [],
        ]);
    }

    public function store(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'firstName' => ['required', 'string', 'max:60'],
            'lastName' => ['required', 'string', 'max:60'],
            'email' => ['required', 'email', 'max:120'],
            'personalEmail' => ['sometimes', 'nullable', 'email', 'max:120'],
            'phone' => ['sometimes', 'nullable', 'string', 'max:32'],
            'dateOfBirth' => ['sometimes', 'nullable', 'date'],
            'jobTitle' => ['required', 'string', 'max:80'],
            'departmentId' => ['required', 'integer', 'exists:departments,id'],
            'designationId' => ['sometimes', 'nullable', 'integer', 'exists:designations,id'],
            'managerId' => ['sometimes', 'nullable', 'integer', 'exists:employees,id'],
            'employmentType' => ['sometimes', 'string', 'max:24'],
            'location' => ['sometimes', 'string', 'max:80'],
            'country' => ['sometimes', 'string', 'max:80'],
            'payrollCurrency' => ['sometimes', 'string', 'max:8'],
            'joiningDate' => ['required', 'date'],
            'offeredSalary' => ['required', 'numeric', 'between:0,10000000'],
            'notes' => ['sometimes', 'string', 'max:500'],
            'seedDefaultChecklist' => ['sometimes', 'boolean'],
        ]);
        $email = strtolower(trim($validated['email']));
        if (Employee::query()->where('email', $email)->exists()) {
            return response()->json(['message' => "An employee with email '{$email}' already exists."], 409);
        }
        $existing = OnboardingRecord::query()->where('email', $email)
            ->whereNotIn('status', ['Cancelled', 'Rejected'])->exists();
        if ($existing) {
            return response()->json(['message' => "An active onboarding record already exists for '{$email}'."], 409);
        }
        $record = DB::transaction(function () use ($validated, $email, $request): OnboardingRecord {
            $record = OnboardingRecord::query()->create([
                'first_name' => trim($validated['firstName']),
                'last_name' => trim($validated['lastName']),
                'email' => $email,
                'personal_email' => trim($validated['personalEmail'] ?? ''),
                'phone' => trim($validated['phone'] ?? ''),
                'date_of_birth' => $validated['dateOfBirth'] ?? null,
                'job_title' => trim($validated['jobTitle']),
                'department_id' => $validated['departmentId'],
                'designation_id' => $validated['designationId'] ?? null,
                'manager_id' => $validated['managerId'] ?? null,
                'employment_type' => $validated['employmentType'] ?? 'FullTime',
                'location' => trim($validated['location'] ?? '') ?: 'Headquarters',
                'country' => trim($validated['country'] ?? '') ?: 'United States',
                'payroll_currency' => strtoupper(trim($validated['payrollCurrency'] ?? 'USD')),
                'joining_date' => $validated['joiningDate'],
                'offered_salary' => $validated['offeredSalary'],
                'status' => 'Draft',
                'completion_percent' => 0,
                'document_ids' => [],
                'notes' => trim($validated['notes'] ?? ''),
                'created_by_user_id' => $request->user()->id,
                'created_at_utc' => now()->utc(),
                'updated_at_utc' => now()->utc(),
            ]);
            if ($validated['seedDefaultChecklist'] ?? true) {
                foreach ($this->defaultTasks($record) as $task) {
                    $record->tasks()->create($task);
                }
                $this->recalculateProgress($record);
                $record->refresh();
            }

            return $record;
        });
        $this->audit($request, 'onboarding.created', $record, [
            'email' => $record->email, 'departmentId' => $record->department_id, 'joiningDate' => $record->joining_date,
        ]);

        return response()->json($this->recordToApi($record, $record->tasks()->count(), $record->tasks()->where('status', 'Completed')->count()), 201);
    }

    public function update(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'firstName' => ['required', 'string', 'max:60'],
            'lastName' => ['required', 'string', 'max:60'],
            'personalEmail' => ['sometimes', 'nullable', 'email', 'max:120'],
            'phone' => ['sometimes', 'nullable', 'string', 'max:32'],
            'dateOfBirth' => ['sometimes', 'nullable', 'date'],
            'jobTitle' => ['required', 'string', 'max:80'],
            'departmentId' => ['required', 'integer', 'exists:departments,id'],
            'designationId' => ['sometimes', 'nullable', 'integer', 'exists:designations,id'],
            'managerId' => ['sometimes', 'nullable', 'integer', 'exists:employees,id'],
            'employmentType' => ['sometimes', 'string', 'max:24'],
            'location' => ['sometimes', 'string', 'max:80'],
            'country' => ['sometimes', 'string', 'max:80'],
            'payrollCurrency' => ['sometimes', 'string', 'max:8'],
            'joiningDate' => ['required', 'date'],
            'offeredSalary' => ['required', 'numeric', 'between:0,10000000'],
            'notes' => ['sometimes', 'string', 'max:500'],
        ]);
        $record = OnboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Onboarding record not found.'], 404);
        }
        if (in_array($record->status, ['Completed', 'Cancelled'], true)) {
            return response()->json(['message' => "Cannot edit an onboarding record in '{$record->status}' status."], 409);
        }
        $record->update([
            'first_name' => trim($validated['firstName']),
            'last_name' => trim($validated['lastName']),
            'personal_email' => trim($validated['personalEmail'] ?? ''),
            'phone' => trim($validated['phone'] ?? ''),
            'date_of_birth' => $validated['dateOfBirth'] ?? null,
            'job_title' => trim($validated['jobTitle']),
            'department_id' => $validated['departmentId'],
            'designation_id' => $validated['designationId'] ?? null,
            'manager_id' => $validated['managerId'] ?? null,
            'employment_type' => $validated['employmentType'] ?? 'FullTime',
            'location' => trim($validated['location'] ?? '') ?: 'Headquarters',
            'country' => trim($validated['country'] ?? '') ?: 'United States',
            'payroll_currency' => strtoupper(trim($validated['payrollCurrency'] ?? 'USD')),
            'joining_date' => $validated['joiningDate'],
            'offered_salary' => $validated['offeredSalary'],
            'notes' => trim($validated['notes'] ?? ''),
            'updated_at_utc' => now()->utc(),
        ]);

        return response()->json($this->recordToApi($record->refresh(), $record->tasks()->count(), $record->tasks()->where('status', 'Completed')->count()));
    }

    public function submitApproval(Request $request, int $id): JsonResponse
    {
        $record = OnboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Onboarding record not found.'], 404);
        }
        if (! in_array($record->status, ['Draft', 'Rejected'], true)) {
            return response()->json(['message' => "Only Draft or Rejected onboarding records can be submitted for approval (current: {$record->status})."], 409);
        }
        $instanceId = $this->startApproval($record, $request->user());
        $record->update([
            'status' => 'PendingApproval',
            'approval_instance_id' => $instanceId,
            'rejection_reason' => null,
            'updated_at_utc' => now()->utc(),
        ]);
        $this->audit($request, 'onboarding.submitted_for_approval', $record->refresh(), ['approvalInstanceId' => $instanceId]);
        $this->notifyEmployee($record->manager_id, 'Onboarding Submitted', 'An onboarding request is awaiting HR approval.', $record->id);

        return response()->json($this->recordToApi($record, $record->tasks()->count(), $record->tasks()->where('status', 'Completed')->count()));
    }

    public function review(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'action' => ['required', 'string', 'in:'.implode(',', self::REVIEW_ACTIONS)],
            'comment' => ['sometimes', 'nullable', 'string', 'max:300'],
        ]);
        $record = OnboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Onboarding record not found.'], 404);
        }
        if ($record->status !== 'PendingApproval') {
            return response()->json(['message' => "Only PendingApproval records can be reviewed (current: {$record->status})."], 409);
        }
        if ($record->approval_instance_id !== null) {
            $actionResult = $this->workflowAction($request, $record->approval_instance_id, $validated['action'], $validated['comment'] ?? null);
            if ($actionResult instanceof JsonResponse) {
                return $actionResult;
            }
            if ($actionResult->status === 'Pending') {
                return response()->json($this->recordToApi($record, $record->tasks()->count(), $record->tasks()->where('status', 'Completed')->count()));
            }
        }
        $record->update([
            'status' => $validated['action'] === 'Approved' ? 'InProgress' : 'Rejected',
            'approved_at_utc' => $validated['action'] === 'Approved' ? now()->utc() : $record->approved_at_utc,
            'rejection_reason' => $validated['action'] === 'Rejected' ? trim($validated['comment'] ?? '') : null,
            'updated_at_utc' => now()->utc(),
        ]);
        $record->refresh();
        $this->audit($request, 'onboarding.'.strtolower($validated['action']), $record, [
            'status' => $record->status, 'comment' => $validated['comment'] ?? null,
        ]);
        $this->notifyUser($record->created_by_user_id, 'Onboarding Reviewed', "Onboarding record #{$record->id} was ".strtolower($validated['action']).'.', $record->id);

        return response()->json($this->recordToApi($record, $record->tasks()->count(), $record->tasks()->where('status', 'Completed')->count()));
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
            'linkedDocumentId' => ['sometimes', 'nullable', 'integer', 'exists:documents,id'],
        ]);
        $record = OnboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Onboarding record not found.'], 404);
        }
        if (in_array($record->status, ['Completed', 'Cancelled'], true)) {
            return response()->json(['message' => "Cannot add tasks to a {$record->status} onboarding record."], 409);
        }
        $task = $record->tasks()->create([
            'title' => trim($validated['title']),
            'description' => trim($validated['description'] ?? ''),
            'category' => $validated['category'] ?? 'HR',
            'assigned_to_employee_id' => $validated['assignedToEmployeeId'] ?? null,
            'assigned_to_name' => $this->employeeName($validated['assignedToEmployeeId'] ?? null),
            'due_date' => $validated['dueDate'] ?? $record->joining_date->toDateString(),
            'status' => 'Pending',
            'is_required' => $validated['isRequired'] ?? true,
            'linked_document_id' => $validated['linkedDocumentId'] ?? null,
            'created_at_utc' => now()->utc(),
        ]);
        $percent = $this->recalculateProgress($record);
        $this->audit($request, 'onboarding.task_added', $record, ['taskId' => $task->id, 'title' => $task->title]);

        return response()->json($this->taskToApi($task), 200, ['X-Completion-Percent' => (string) $percent]);
    }

    public function updateTaskStatus(Request $request, int $id, int $taskId): JsonResponse
    {
        $validated = $request->validate([
            'status' => ['required', 'string', 'in:'.implode(',', self::TASK_STATUSES)],
            'linkedDocumentId' => ['sometimes', 'nullable', 'integer', 'exists:documents,id'],
        ]);
        $record = OnboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Onboarding record not found.'], 404);
        }
        if (in_array($record->status, ['Completed', 'Cancelled'], true)) {
            return response()->json(['message' => "Cannot modify tasks for a {$record->status} onboarding record."], 409);
        }
        $task = $record->tasks()->find($taskId);
        if ($task === null) {
            return response()->json(['message' => 'Onboarding task not found.'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $actor['canManage']
            && ($task->assigned_to_employee_id === null
                || ! in_array((int) $task->assigned_to_employee_id, $actor['scope'], true))) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $task->update([
            'status' => $validated['status'],
            'completed_at_utc' => $validated['status'] === 'Completed' ? now()->utc() : null,
            'completed_by_user_id' => $validated['status'] === 'Completed' ? $request->user()->id : null,
            'linked_document_id' => $validated['linkedDocumentId'] ?? $task->linked_document_id,
        ]);
        $percent = $this->recalculateProgress($record);
        $this->audit($request, 'onboarding.task_status_updated', $record, ['taskId' => $task->id, 'status' => $task->status]);

        return response()->json([
            'task' => $this->taskToApi($task->refresh()),
            'completionPercent' => $percent,
        ]);
    }

    public function deleteTask(Request $request, int $id, int $taskId): JsonResponse
    {
        $record = OnboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Onboarding record not found.'], 404);
        }
        if (in_array($record->status, ['Completed', 'Cancelled'], true)) {
            return response()->json(['message' => "Cannot delete tasks from a {$record->status} onboarding record."], 409);
        }
        $deleted = $record->tasks()->whereKey($taskId)->delete();
        if ($deleted === 0) {
            return response()->json(['message' => 'Onboarding task not found.'], 404);
        }
        $percent = $this->recalculateProgress($record);
        $this->audit($request, 'onboarding.task_deleted', $record, ['taskId' => $taskId, 'completionPercent' => $percent]);

        return response()->json(['deleted' => true, 'completionPercent' => $percent]);
    }

    public function linkDocument(Request $request, int $id, int $documentId): JsonResponse
    {
        $record = OnboardingRecord::query()->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Onboarding record not found.'], 404);
        }
        if (! DocumentMetadata::query()->whereKey($documentId)->exists()) {
            return response()->json(['message' => 'Document not found.'], 404);
        }
        $ids = $record->document_ids ?? [];
        $ids[] = $documentId;
        $record->update(['document_ids' => array_values(array_unique($ids)), 'updated_at_utc' => now()->utc()]);
        $this->audit($request, 'onboarding.document_linked', $record, ['documentId' => $documentId]);

        return response()->json($this->recordToApi($record->refresh(), $record->tasks()->count(), $record->tasks()->where('status', 'Completed')->count()));
    }

    public function completeAndCreateEmployee(Request $request, int $id): JsonResponse
    {
        $record = OnboardingRecord::query()->with('tasks')->find($id);
        if ($record === null) {
            return response()->json(['message' => 'Onboarding record not found.'], 404);
        }
        if ($record->created_employee_id !== null || $record->status === 'Completed') {
            return response()->json(['message' => 'Onboarding is already completed and linked to an employee record.'], 409);
        }
        if (! in_array($record->status, ['Approved', 'InProgress'], true)) {
            return response()->json(['message' => "Onboarding must be Approved or InProgress before creating an employee (current: {$record->status})."], 409);
        }
        $incomplete = $record->tasks()->where('is_required', true)->where('status', '!=', 'Completed')->count();
        if ($incomplete > 0) {
            return response()->json(['message' => "There are {$incomplete} required onboarding task(s) still incomplete."], 400);
        }
        if (Employee::query()->where('email', $record->email)->exists()) {
            return response()->json(['message' => "Cannot create duplicate employee: email '{$record->email}' already exists."], 409);
        }
        $result = DB::transaction(function () use ($record): array {
            $locked = OnboardingRecord::query()->lockForUpdate()->find($record->id);
            if ($locked->created_employee_id !== null || $locked->status === 'Completed') {
                return ['status' => 409, 'message' => 'Onboarding record was already completed or modified concurrently.'];
            }
            $employee = $this->createEmployee($locked);
            if (Employee::query()->whereKey($employee->id)->exists() === false) {
                return ['status' => 500, 'message' => 'Unable to create employee record.'];
            }
            $locked->update([
                'status' => 'Completed',
                'completion_percent' => 100,
                'created_employee_id' => $employee->id,
                'completed_at_utc' => now()->utc(),
                'updated_at_utc' => now()->utc(),
            ]);

            return ['record' => $locked->fresh(), 'employee' => $employee];
        });
        if (isset($result['status'])) {
            return response()->json(['message' => $result['message']], $result['status']);
        }
        $updated = $result['record'];
        $employee = $result['employee'];
        $this->audit($request, 'onboarding.completed_employee_created', $updated, [
            'createdEmployeeId' => $employee->id, 'employeeCode' => $employee->employee_code,
        ]);
        $this->notifyEmployee($updated->manager_id, 'Onboarding Completed', 'A new team member onboarding has been completed.', $updated->id);

        return response()->json([
            'record' => $this->recordToApi($updated, $updated->tasks()->count(), $updated->tasks()->where('status', 'Completed')->count()),
            'employee' => $this->employeeToApi($employee),
        ]);
    }

    private function filters(Request $request): array
    {
        return $request->validate([
            'status' => ['sometimes', 'nullable', 'string', 'in:'.implode(',', self::STATUSES)],
            'departmentId' => ['sometimes', 'nullable', 'integer', 'exists:departments,id'],
            'search' => ['sometimes', 'nullable', 'string', 'max:100'],
        ]);
    }

    private function actor(?User $user): array
    {
        $permissions = Role::query()->with('permissions')->where('code', $user?->role)->first()?->permissions
            ->pluck('key')->all() ?? [];
        $canManage = $user?->role === 'SuperAdmin' || in_array('onboarding.manage', $permissions, true);
        $employeeId = $user?->employee_id
            ?? Employee::query()->where('email', $user?->email)->value('id');
        $scope = $employeeId === null ? [] : Employee::query()
            ->where('id', $employeeId)
            ->orWhere('manager_id', $employeeId)
            ->orWhere('team_leader_id', $employeeId)
            ->pluck('id')->map(fn ($id): int => (int) $id)->all();

        return ['user' => $user, 'canManage' => $canManage, 'employeeId' => $employeeId, 'scope' => $scope];
    }

    private function records(array $actor, array $filters): array
    {
        $query = OnboardingRecord::query()->with(['tasks', 'department', 'manager'])->orderByDesc('created_at_utc');
        if (! $actor['canManage']) {
            $user = $actor['user'];
            $query->where(function (Builder $builder) use ($actor, $user): void {
                $builder->where('created_by_user_id', $user->id)->orWhere('email', strtolower($user->email));
                if ($actor['scope'] !== []) {
                    $builder->orWhereIn('manager_id', $actor['scope'])
                        ->orWhereIn('created_employee_id', $actor['scope']);
                }
            });
        }
        if (! empty($filters['status'])) {
            $query->where('status', $filters['status']);
        }
        if (! empty($filters['departmentId'])) {
            $query->where('department_id', $filters['departmentId']);
        }
        if (! empty($filters['search'])) {
            $term = '%'.addcslashes(trim($filters['search']), '%_\\').'%';
            $query->where(fn (Builder $builder) => $builder
                ->where('first_name', 'like', $term)->orWhere('last_name', 'like', $term)
                ->orWhere('email', 'like', $term)->orWhere('job_title', 'like', $term));
        }

        return $query->get()->map(fn (OnboardingRecord $record): array => $this->recordToApi(
            $record,
            $record->tasks->count(),
            $record->tasks->where('status', 'Completed')->count(),
        ))->all();
    }

    private function buildSummary(array $items): array
    {
        $statuses = collect($items)->countBy('status');

        return [
            'totalRecords' => count($items),
            'draftCount' => $statuses->get('Draft', 0),
            'pendingApprovalCount' => $statuses->get('PendingApproval', 0),
            'inProgressCount' => $statuses->get('InProgress', 0) + $statuses->get('Approved', 0),
            'completedCount' => $statuses->get('Completed', 0),
            'upcomingJoinersNext30Days' => collect($items)->filter(fn (array $item): bool => ! in_array($item['status'], ['Completed', 'Cancelled', 'Rejected'], true)
                && $item['joiningDate'] >= now('UTC')->toDateString()
                && $item['joiningDate'] <= now('UTC')->addDays(30)->toDateString())->count(),
            'rejectedCount' => $statuses->get('Rejected', 0),
            'cancelledCount' => $statuses->get('Cancelled', 0),
            'averageCompletionPercent' => count($items) === 0 ? 0 : (int) round(collect($items)->avg('completionPercent')),
        ];
    }

    private function canAccess(OnboardingRecord $record, array $actor): bool
    {
        if ($actor['canManage']) {
            return true;
        }
        $user = $actor['user'];

        return $record->created_by_user_id === $user->id
            || strtolower($record->email) === strtolower($user->email)
            || ($record->manager_id !== null && in_array((int) $record->manager_id, $actor['scope'], true))
            || ($record->created_employee_id !== null && in_array((int) $record->created_employee_id, $actor['scope'], true));
    }

    private function defaultTasks(OnboardingRecord $record): array
    {
        return [
            [
                'title' => 'Collect signed offer letter & ID verification',
                'description' => 'Upload signed offer letter and government-issued ID documents.',
                'category' => 'Documents',
                'due_date' => $record->joining_date->copy()->subDays(2)->toDateString(),
                'status' => 'Pending',
                'is_required' => true,
                'created_at_utc' => now()->utc(),
            ],
            [
                'title' => 'Provision corporate email & system accounts',
                'description' => 'Create email, SSO access, and department tool permissions.',
                'category' => 'IT',
                'due_date' => $record->joining_date->toDateString(),
                'status' => 'Pending',
                'is_required' => true,
                'created_at_utc' => now()->utc(),
            ],
            [
                'title' => 'Allocate laptop & office access badge',
                'description' => 'Assign hardware from Asset Management and verify handover.',
                'category' => 'IT',
                'due_date' => $record->joining_date->toDateString(),
                'status' => 'Pending',
                'is_required' => true,
                'created_at_utc' => now()->utc(),
            ],
            [
                'title' => 'HR policy & benefits orientation',
                'description' => 'Complete handbook acknowledgement, payroll setup, and leave policy briefing.',
                'category' => 'HR',
                'due_date' => $record->joining_date->copy()->addDays(3)->toDateString(),
                'status' => 'Pending',
                'is_required' => true,
                'created_at_utc' => now()->utc(),
            ],
            [
                'title' => 'Manager welcome & 30-60-90 day goals',
                'description' => 'Schedule intro meeting with team and align on initial goals.',
                'category' => 'Manager',
                'assigned_to_employee_id' => $record->manager_id,
                'assigned_to_name' => $this->employeeName($record->manager_id),
                'due_date' => $record->joining_date->copy()->addDays(7)->toDateString(),
                'status' => 'Pending',
                'is_required' => false,
                'created_at_utc' => now()->utc(),
            ],
        ];
    }

    private function recalculateProgress(OnboardingRecord $record): int
    {
        $total = $record->tasks()->count();
        $completed = $record->tasks()->where('status', 'Completed')->count();
        $percent = $total === 0 ? 0 : (int) round($completed * 100 / $total);
        $record->update(['completion_percent' => $percent, 'updated_at_utc' => now()->utc()]);

        return $percent;
    }

    private function startApproval(OnboardingRecord $record, User $actor): ?int
    {
        $workflow = ApprovalWorkflow::query()->with('steps')->where('module', 'Onboarding')
            ->where('is_active', true)
            ->where(fn (Builder $query) => $query->where('department_id', $record->department_id)->orWhereNull('department_id'))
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
            'module' => 'Onboarding',
            'entity_type' => 'OnboardingRecord',
            'entity_id' => $record->id,
            'requester_employee_id' => $record->manager_id,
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
            if ($action === 'Approved' && collect($snapshots)->contains(
                fn (array $step): bool => in_array($actor->id, $step['approvedByUserIds'] ?? [], true),
            )) {
                return response()->json(['message' => 'You have already approved a step on this approval instance.'], 409);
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
            $nextStatus = 'Pending';
            $nextOrder = $instance->current_step_order;
            if ($action === 'Approved') {
                $current['approvedByUserIds'][] = $actor->id;
                $current['stepStatus'] = 'Approved';
                $current['completedAtUtc'] = $now->toISOString();
                $snapshots[$index] = $current;
                $next = collect($snapshots)->filter(
                    fn (array $step): bool => (int) $step['stepOrder'] > $instance->current_step_order
                        && ($step['stepStatus'] ?? 'Pending') === 'Pending',
                )->sortBy('stepOrder')->first();
                if ($next === null) {
                    $nextStatus = 'Approved';
                } else {
                    $nextOrder = (int) $next['stepOrder'];
                }
            } else {
                $current['stepStatus'] = 'Rejected';
                $current['completedAtUtc'] = $now->toISOString();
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
                'status' => $nextStatus,
                'currentStepOrder' => $nextOrder,
                'comment' => $comment,
            ]);

            return $instance->fresh();
        });
    }

    private function recordToApi(OnboardingRecord $record, int $taskCount = 0, int $completedTaskCount = 0): array
    {
        return [
            'id' => $record->id,
            'firstName' => $record->first_name,
            'lastName' => $record->last_name,
            'fullName' => trim($record->first_name.' '.$record->last_name),
            'email' => $record->email,
            'personalEmail' => $record->personal_email,
            'phone' => $record->phone,
            'dateOfBirth' => $record->date_of_birth?->toDateString(),
            'jobTitle' => $record->job_title,
            'departmentId' => $record->department_id,
            'departmentName' => $record->department?->name ?? Department::query()->whereKey($record->department_id)->value('name'),
            'designationId' => $record->designation_id,
            'designationName' => $record->designation_id ? Designation::query()->whereKey($record->designation_id)->value('name') : null,
            'managerId' => $record->manager_id,
            'managerName' => $this->employeeName($record->manager_id),
            'employmentType' => $record->employment_type,
            'location' => $record->location,
            'country' => $record->country,
            'payrollCurrency' => $record->payroll_currency,
            'joiningDate' => $record->joining_date?->toDateString(),
            'offeredSalary' => (float) $record->offered_salary,
            'status' => $record->status,
            'completionPercent' => $record->completion_percent,
            'totalTasks' => $taskCount,
            'completedTasks' => $completedTaskCount,
            'approvalInstanceId' => $record->approval_instance_id,
            'createdEmployeeId' => $record->created_employee_id,
            'documentIds' => $record->document_ids ?? [],
            'notes' => $record->notes,
            'rejectionReason' => $record->rejection_reason,
            'createdByUserId' => $record->created_by_user_id,
            'createdAtUtc' => $record->created_at_utc?->toISOString(),
            'updatedAtUtc' => $record->updated_at_utc?->toISOString(),
            'approvedAtUtc' => $record->approved_at_utc?->toISOString(),
            'completedAtUtc' => $record->completed_at_utc?->toISOString(),
        ];
    }

    private function taskToApi(OnboardingTask $task): array
    {
        return [
            'id' => $task->id,
            'onboardingId' => $task->onboarding_id,
            'title' => $task->title,
            'description' => $task->description,
            'category' => $task->category,
            'assignedToEmployeeId' => $task->assigned_to_employee_id,
            'assignedToName' => $task->assigned_to_name,
            'dueDate' => $task->due_date?->toDateString(),
            'status' => $task->status,
            'isRequired' => $task->is_required,
            'linkedDocumentId' => $task->linked_document_id,
            'completedAtUtc' => $task->completed_at_utc?->toISOString(),
            'completedByUserId' => $task->completed_by_user_id,
            'createdAtUtc' => $task->created_at_utc?->toISOString(),
        ];
    }

    private function documentToApi(DocumentMetadata $document): array
    {
        return [
            'id' => $document->id,
            'fileName' => $document->file_name,
            'contentType' => $document->content_type,
            'category' => $document->category,
            'uploadedAtUtc' => $document->uploaded_at_utc?->toISOString(),
        ];
    }

    private function approvalToApi(ApprovalInstance $instance): array
    {
        return [
            'id' => $instance->id,
            'workflowId' => $instance->workflow_id,
            'workflowNameSnapshot' => $instance->workflow_name_snapshot,
            'module' => $instance->module,
            'entityType' => $instance->entity_type,
            'entityId' => $instance->entity_id,
            'requesterEmployeeId' => $instance->requester_employee_id,
            'requesterUserId' => $instance->requester_user_id,
            'currentStepOrder' => $instance->current_step_order,
            'status' => $instance->status,
            'stepSnapshots' => $instance->step_snapshots,
            'createdAtUtc' => $instance->created_at?->toISOString(),
            'completedAtUtc' => $instance->completed_at_utc?->toISOString(),
        ];
    }

    private function approvalActionToApi(ApprovalActionRecord $action): array
    {
        return [
            'id' => $action->id,
            'instanceId' => $action->instance_id,
            'stepOrder' => $action->step_order,
            'action' => $action->action,
            'actorUserId' => $action->actor_user_id,
            'actorEmail' => $action->actor_email,
            'actorRole' => $action->actor_role,
            'comment' => $action->comment,
            'timestampUtc' => $action->timestamp_utc?->toISOString(),
        ];
    }

    private function createEmployee(OnboardingRecord $record): Employee
    {
        $next = (int) Employee::query()->max('id') + 1;
        do {
            $code = 'EMP-'.str_pad((string) $next, 4, '0', STR_PAD_LEFT);
            $next++;
        } while (Employee::query()->where('employee_code', $code)->exists());

        return Employee::query()->create([
            'employee_code' => $code,
            'first_name' => $record->first_name,
            'last_name' => $record->last_name,
            'email' => $record->email,
            'personal_email' => $record->personal_email,
            'phone' => $record->phone,
            'date_of_birth' => $record->date_of_birth,
            'job_title' => $record->job_title,
            'department_id' => $record->department_id,
            'designation_id' => $record->designation_id,
            'manager_id' => $record->manager_id,
            'employment_type' => $record->employment_type,
            'location' => $record->location,
            'country' => $record->country,
            'payroll_currency' => $record->payroll_currency,
            'hire_date' => $record->joining_date,
            'salary' => $record->offered_salary,
            'status' => 'Probation',
        ]);
    }

    private function employeeToApi(Employee $employee): array
    {
        return [
            'id' => $employee->id,
            'employeeCode' => $employee->employee_code,
            'firstName' => $employee->first_name,
            'lastName' => $employee->last_name,
            'fullName' => trim($employee->first_name.' '.$employee->last_name),
            'email' => $employee->email,
            'personalEmail' => $employee->personal_email,
            'phone' => $employee->phone,
            'jobTitle' => $employee->job_title,
            'departmentId' => $employee->department_id,
            'designationId' => $employee->designation_id,
            'managerId' => $employee->manager_id,
            'employmentType' => $employee->employment_type,
            'location' => $employee->location,
            'country' => $employee->country,
            'payrollCurrency' => $employee->payroll_currency,
            'hireDate' => $employee->hire_date?->toDateString(),
            'salary' => (float) $employee->salary,
            'status' => $employee->status,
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
            $this->notifyUser((int) $userId, $title, $message, $referenceId);
        }
    }

    private function notifyUser(int $userId, string $title, string $message, int $referenceId): void
    {
        NotificationRecord::query()->create([
            'recipient_user_id' => $userId,
            'title' => $title,
            'message' => $message,
            'type' => 'Info',
            'category' => 'Workflow',
            'module' => 'Onboarding',
            'reference_id' => $referenceId,
            'link_url' => '/onboarding/'.$referenceId,
            'is_read' => false,
            'created_at_utc' => now()->utc(),
        ]);
    }

    private function audit(Request $request, string $action, OnboardingRecord|ApprovalInstance $entity, array $after): void
    {
        $actor = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $actor->id,
            'actor_email' => $actor->email,
            'actor_role' => $actor->role,
            'action' => $action,
            'module' => 'Onboarding',
            'entity_type' => $entity instanceof OnboardingRecord ? 'OnboardingRecord' : 'ApprovalInstance',
            'entity_id' => (string) $entity->id,
            'after_json' => json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'timestamp_utc' => now()->utc(),
        ]);
    }
}
