<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use App\Models\RefreshToken;
use App\Models\User;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

class UsersController extends Controller
{
    private const ROLES = ['Employee', 'TeamLeader', 'Manager', 'HR', 'SuperAdmin'];

    public function index(): JsonResponse
    {
        return response()->json(User::query()
            ->orderBy('id')
            ->get()
            ->map(fn (User $user): array => $this->toApi($user)));
    }

    public function updateRole(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'role' => ['required', 'string', 'in:'.implode(',', self::ROLES)],
            'employeeId' => ['sometimes', 'nullable', 'integer', 'exists:employees,id'],
            'departmentId' => ['sometimes', 'nullable', 'integer', 'exists:departments,id'],
            'reason' => ['sometimes', 'nullable', 'string', 'max:200'],
        ]);
        $actor = $request->user();
        $target = User::query()->find($id);
        if ($target === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        if (($validated['role'] === 'SuperAdmin' || $target->role === 'SuperAdmin') && $actor->role !== 'SuperAdmin') {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }

        $before = [
            'role' => $target->role,
            'employeeId' => $target->employee_id,
            'departmentId' => $target->department_id,
        ];
        $changes = ['role' => $validated['role']];
        if (array_key_exists('employeeId', $validated)) {
            $changes['employee_id'] = $validated['employeeId'];
        }
        if (array_key_exists('departmentId', $validated)) {
            $changes['department_id'] = $validated['departmentId'];
        }
        $target->update($changes);
        $target->refresh();
        $this->audit($request, 'user.role_changed', $target, $before, [
            'role' => $target->role,
            'employeeId' => $target->employee_id,
            'departmentId' => $target->department_id,
        ], $validated['reason'] ?? "Changed role from {$before['role']} to {$target->role}.");

        return response()->json($this->toApi($target));
    }

    public function updateStatus(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'isActive' => ['required', 'boolean'],
            'reason' => ['sometimes', 'nullable', 'string', 'max:200'],
        ]);
        $actor = $request->user();
        if ($id === $actor->id && ! $validated['isActive']) {
            return response()->json(['message' => 'You cannot deactivate your own account.'], 400);
        }

        $target = User::query()->find($id);
        if ($target === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        if ($target->role === 'SuperAdmin' && $actor->role !== 'SuperAdmin') {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }

        $before = ['isActive' => $target->is_active];
        DB::transaction(function () use ($target, $validated): void {
            $target->update(['is_active' => $validated['isActive']]);
            if (! $validated['isActive']) {
                $target->tokens()->delete();
                RefreshToken::query()->where('user_id', $target->id)->whereNull('revoked_at_utc')->update([
                    'revoked_at_utc' => now(),
                    'updated_at' => now(),
                ]);
            }
        });
        $target->refresh();
        $this->audit(
            $request,
            $validated['isActive'] ? 'user.activated' : 'user.deactivated',
            $target,
            $before,
            ['isActive' => $target->is_active],
            $validated['reason'] ?? null,
        );

        return response()->json($this->toApi($target));
    }

    private function toApi(User $user): array
    {
        return [
            'id' => $user->id,
            'fullName' => $user->full_name,
            'email' => $user->email,
            'role' => $user->role,
            'isActive' => $user->is_active,
            'isVerified' => $user->is_verified,
            'employeeId' => $user->employee_id,
            'departmentId' => $user->department_id,
            'createdAtUtc' => $user->created_at?->toISOString(),
            'lastLoginAtUtc' => $user->last_login_at_utc?->toISOString(),
        ];
    }

    private function audit(Request $request, string $action, User $target, array $before, array $after, ?string $notes): void
    {
        $actor = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $actor->id,
            'actor_email' => $actor->email,
            'actor_role' => $actor->role,
            'action' => $action,
            'module' => 'RBAC',
            'entity_type' => 'User',
            'entity_id' => (string) $target->id,
            'before_json' => json_encode($before, JSON_THROW_ON_ERROR),
            'after_json' => json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'notes' => $notes,
            'timestamp_utc' => now(),
        ]);
    }
}
