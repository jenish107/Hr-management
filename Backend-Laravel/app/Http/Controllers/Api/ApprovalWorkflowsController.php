<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\ApprovalActionRecord;
use App\Models\ApprovalInstance;
use App\Models\ApprovalWorkflow;
use App\Models\ApprovalWorkflowStep;
use App\Models\AuditLog;
use App\Models\Employee;
use App\Models\Role;
use App\Models\User;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

class ApprovalWorkflowsController extends Controller
{
    private const APPROVER_TYPES = ['Role', 'ReportingManager', 'TeamLeader', 'SpecificUser'];
    private const ROLES = ['Employee', 'TeamLeader', 'Manager', 'HR', 'SuperAdmin'];
    private const ACTIONS = ['Approved', 'Rejected', 'SentBack', 'Cancelled'];

    public function index(Request $request): JsonResponse
    {
        $validated = $request->validate(['module' => ['sometimes', 'nullable', 'string', 'max:40']]);
        $query = ApprovalWorkflow::query()->with('steps')->orderByDesc('id');
        if (! empty($validated['module'])) {
            $query->where('module', trim($validated['module']));
        }

        return response()->json($query->get()->map(fn (ApprovalWorkflow $workflow): array => $this->workflowToApi($workflow)));
    }

    public function store(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'name' => ['required', 'string', 'max:100'],
            'module' => ['required', 'string', 'max:40'],
            'description' => ['sometimes', 'nullable', 'string', 'max:240'],
            'departmentId' => ['sometimes', 'nullable', 'integer', 'exists:departments,id'],
            'isActive' => ['sometimes', 'boolean'],
            'steps' => ['sometimes', 'array'],
            'steps.*.stepOrder' => ['required', 'integer', 'min:1', 'max:20'],
            'steps.*.name' => ['required', 'string', 'max:80'],
            'steps.*.approverType' => ['required', 'string', 'in:'.implode(',', self::APPROVER_TYPES)],
            'steps.*.approverRole' => ['nullable', 'string', 'in:'.implode(',', self::ROLES)],
            'steps.*.approverUserId' => ['nullable', 'integer', 'exists:users,id'],
            'steps.*.isParallel' => ['sometimes', 'boolean'],
            'steps.*.isRequired' => ['sometimes', 'boolean'],
        ]);
        $steps = $validated['steps'] ?? [];
        $stepOrders = array_column($steps, 'stepOrder');
        if (count($stepOrders) !== count(array_unique($stepOrders))) {
            return response()->json(['message' => 'Each workflow step must have a unique step order.'], 422);
        }

        $workflow = DB::transaction(function () use ($validated, $steps): ApprovalWorkflow {
            $workflow = ApprovalWorkflow::query()->create([
                'name' => trim($validated['name']),
                'module' => trim($validated['module']),
                'description' => trim($validated['description'] ?? ''),
                'department_id' => $validated['departmentId'] ?? null,
                'is_active' => $validated['isActive'] ?? true,
            ]);
            foreach ($steps as $step) {
                $workflow->steps()->create([
                    'step_order' => $step['stepOrder'],
                    'name' => trim($step['name']),
                    'approver_type' => $step['approverType'],
                    'approver_role' => $step['approverRole'] ?? null,
                    'approver_user_id' => $step['approverUserId'] ?? null,
                    'is_parallel' => $step['isParallel'] ?? false,
                    'is_required' => $step['isRequired'] ?? true,
                ]);
            }

            return $workflow->load('steps');
        });
        $this->audit($request, 'workflow.created', 'ApprovalWorkflow', $workflow->id, [
            'name' => $workflow->name,
            'module' => $workflow->module,
            'stepCount' => $workflow->steps->count(),
        ]);

        return response()->json($this->workflowToApi($workflow));
    }

    public function setActive(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate(['isActive' => ['required', 'boolean']]);
        $workflow = ApprovalWorkflow::query()->with('steps')->find($id);
        if ($workflow === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $workflow->update(['is_active' => $validated['isActive']]);
        $workflow->refresh()->load('steps');

        return response()->json($this->workflowToApi($workflow));
    }

    public function showInstance(Request $request, int $id): JsonResponse
    {
        $instance = ApprovalInstance::query()->with('actions')->find($id);
        if ($instance === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $actor = $request->user();
        $permissions = Role::query()->with('permissions')->where('code', $actor->role)->first()?->permissions
            ->pluck('key')->all() ?? [];
        $isPrivileged = $actor->role === 'SuperAdmin' || count(array_intersect($permissions, [
            'settings.view', 'leave.approve', 'expense.approve', 'payroll.approve',
        ])) > 0;
        if (! $isPrivileged && $instance->requester_user_id !== $actor->id) {
            $scopedIds = $this->scopedEmployeeIds($actor);
            if ($instance->requester_employee_id === null || ! in_array($instance->requester_employee_id, $scopedIds, true)) {
                return response()->json(['message' => 'This action is unauthorized.'], 403);
            }
        }

        return response()->json([
            'instance' => $this->instanceToApi($instance),
            'actions' => $instance->actions->map(fn (ApprovalActionRecord $action): array => $this->actionToApi($action)),
        ]);
    }

    public function performAction(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'action' => ['required', 'string', 'in:'.implode(',', self::ACTIONS)],
            'comment' => ['sometimes', 'nullable', 'string', 'max:240'],
        ]);
        $actor = $request->user();
        $result = DB::transaction(function () use ($id, $validated, $actor): array {
            $instance = ApprovalInstance::query()->lockForUpdate()->find($id);
            if ($instance === null) {
                return ['error' => 'Approval instance not found.', 'status' => 404];
            }
            if ($instance->status !== 'Pending') {
                return ['error' => "Approval instance is already {$instance->status}.", 'status' => 409];
            }
            $actedStepOrder = $instance->current_step_order;
            $snapshots = $instance->step_snapshots ?? [];
            $currentIndex = collect($snapshots)->search(fn (array $step): bool => (int) $step['stepOrder'] === $instance->current_step_order);
            if ($currentIndex === false) {
                return ['error' => 'No active workflow step found.', 'status' => 400];
            }
            $action = $validated['action'];
            $current = $snapshots[$currentIndex];
            if ($action === 'Approved' && collect($snapshots)->contains(
                fn (array $step): bool => in_array($actor->id, $step['approvedByUserIds'] ?? [], true),
            )) {
                return ['error' => 'You have already approved a step on this approval instance.', 'status' => 409];
            }
            if (in_array($actor->id, $current['approvedByUserIds'] ?? [], true)) {
                return ['error' => 'You have already acted on this approval step.', 'status' => 409];
            }

            $roleAllowed = ($current['approverType'] ?? '') === 'Role'
                && strcasecmp((string) ($current['approverRole'] ?? ''), $actor->role) === 0;
            $userAllowed = ($current['approverType'] ?? '') === 'SpecificUser'
                && (int) ($current['approverUserId'] ?? 0) === $actor->id;
            if ($action !== 'Cancelled' && $actor->role !== 'SuperAdmin' && $actor->role !== 'HR' && ! $roleAllowed && ! $userAllowed) {
                $required = $current['approverRole'] ?? $current['approverType'] ?? 'approver';

                return ['error' => "Current step '{$current['name']}' requires {$required} approval.", 'status' => 403];
            }

            $now = now()->utc();
            $nextStatus = $instance->status;
            $nextStepOrder = $instance->current_step_order;
            $completedAt = null;
            if ($action === 'Approved') {
                $current['approvedByUserIds'][] = $actor->id;
                $current['stepStatus'] = 'Approved';
                $current['completedAtUtc'] = $now->toISOString();
                $snapshots[$currentIndex] = $current;
                $nextSteps = collect($snapshots)
                    ->filter(fn (array $step): bool => (int) $step['stepOrder'] > $instance->current_step_order && ($step['stepStatus'] ?? 'Pending') === 'Pending')
                    ->sortBy('stepOrder');
                if ($nextSteps->isEmpty()) {
                    $nextStatus = 'Approved';
                    $completedAt = $now;
                } else {
                    $nextStepOrder = (int) $nextSteps->first()['stepOrder'];
                }
            } elseif ($action === 'Rejected') {
                $current['stepStatus'] = 'Rejected';
                $current['completedAtUtc'] = $now->toISOString();
                $snapshots[$currentIndex] = $current;
                $nextStatus = 'Rejected';
                $completedAt = $now;
            } elseif ($action === 'SentBack') {
                $current['stepStatus'] = 'SentBack';
                $snapshots[$currentIndex] = $current;
                $nextStatus = 'SentBack';
            } else {
                $nextStatus = 'Cancelled';
                $completedAt = $now;
            }

            $instance->update([
                'status' => $nextStatus,
                'current_step_order' => $nextStepOrder,
                'step_snapshots' => $snapshots,
                'completed_at_utc' => $completedAt,
            ]);
            $instance->actions()->create([
                'step_order' => $actedStepOrder,
                'action' => $action,
                'actor_user_id' => $actor->id,
                'actor_email' => $actor->email,
                'actor_role' => $actor->role,
                'comment' => isset($validated['comment']) ? trim($validated['comment']) : null,
                'timestamp_utc' => $now,
            ]);

            return ['instance' => $instance->fresh()];
        });
        if (isset($result['error'])) {
            return response()->json(['message' => $result['error']], $result['status']);
        }

        $instance = $result['instance'];
        $this->audit($request, 'workflow.'.strtolower($validated['action']), 'ApprovalInstance', $instance->id, [
            'status' => $instance->status,
            'currentStepOrder' => $instance->current_step_order,
            'comment' => $validated['comment'] ?? null,
        ]);

        return response()->json($this->instanceToApi($instance));
    }

    private function workflowToApi(ApprovalWorkflow $workflow): array
    {
        return [
            'id' => $workflow->id,
            'name' => $workflow->name,
            'module' => $workflow->module,
            'description' => $workflow->description,
            'departmentId' => $workflow->department_id,
            'isActive' => $workflow->is_active,
            'createdAtUtc' => $workflow->created_at?->toISOString(),
            'steps' => $workflow->steps->map(fn (ApprovalWorkflowStep $step): array => [
                'id' => $step->id,
                'workflowId' => $step->workflow_id,
                'stepOrder' => $step->step_order,
                'name' => $step->name,
                'approverType' => $step->approver_type,
                'approverRole' => $step->approver_role,
                'approverUserId' => $step->approver_user_id,
                'isParallel' => $step->is_parallel,
                'isRequired' => $step->is_required,
            ])->values(),
        ];
    }

    private function instanceToApi(ApprovalInstance $instance): array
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

    private function actionToApi(ApprovalActionRecord $action): array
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

    private function scopedEmployeeIds(User $actor): array
    {
        if ($actor->employee_id === null) {
            return [];
        }

        return Employee::query()
            ->where('id', $actor->employee_id)
            ->orWhere('manager_id', $actor->employee_id)
            ->orWhere('team_leader_id', $actor->employee_id)
            ->pluck('id')
            ->map(fn ($id): int => (int) $id)
            ->all();
    }

    private function audit(Request $request, string $action, string $entityType, int $entityId, array $after): void
    {
        $actor = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $actor->id,
            'actor_email' => $actor->email,
            'actor_role' => $actor->role,
            'action' => $action,
            'module' => 'Workflow',
            'entity_type' => $entityType,
            'entity_id' => (string) $entityId,
            'after_json' => json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'timestamp_utc' => now(),
        ]);
    }
}
