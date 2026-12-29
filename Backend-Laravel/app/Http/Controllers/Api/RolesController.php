<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use App\Models\Permission;
use App\Models\Role;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;

class RolesController extends Controller
{
    public function index(): JsonResponse
    {
        return response()->json(Role::query()
            ->with('permissions')
            ->orderByDesc('hierarchy_level')
            ->get()
            ->map(fn (Role $role): array => $this->roleToApi($role)));
    }

    public function permissions(): JsonResponse
    {
        return response()->json(Permission::query()
            ->orderBy('module')
            ->orderBy('key')
            ->get()
            ->map(fn (Permission $permission): array => [
                'id' => $permission->id,
                'key' => $permission->key,
                'module' => $permission->module,
                'description' => $permission->description ?? '',
            ]));
    }

    public function updatePermissions(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'permissions' => ['present', 'array'],
            'permissions.*' => ['string', 'max:120'],
        ]);
        $role = Role::query()->with('permissions')->find($id);
        if ($role === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        if (strcasecmp($role->code, 'SuperAdmin') === 0) {
            return response()->json(['message' => 'Super Admin permissions cannot be restricted.'], 400);
        }

        $keys = array_values(array_unique(array_filter(
            array_map('trim', $validated['permissions']),
            fn (string $key): bool => $key !== '',
        )));
        sort($keys, SORT_STRING);
        $before = $role->permissions->pluck('key')->sort()->values()->all();
        $validIds = Permission::query()->whereIn('key', $keys)->pluck('id')->all();
        $role->permissions()->sync($validIds);
        $role->load('permissions');

        $user = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $user->id,
            'actor_email' => $user->email,
            'actor_role' => $user->role,
            'action' => 'role.permissions_updated',
            'module' => 'RBAC',
            'entity_type' => 'Role',
            'entity_id' => (string) $role->id,
            'before_json' => json_encode(['permissions' => $before], JSON_THROW_ON_ERROR),
            'after_json' => json_encode(['permissions' => $role->permissions->pluck('key')->sort()->values()->all()], JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'notes' => "Updated permissions for role {$role->name}.",
            'timestamp_utc' => now(),
        ]);

        return response()->json($this->roleToApi($role));
    }

    private function roleToApi(Role $role): array
    {
        return [
            'id' => $role->id,
            'code' => $role->code,
            'name' => $role->name,
            'description' => $role->description ?? '',
            'hierarchyLevel' => $role->hierarchy_level,
            'isSystem' => $role->is_system,
            'permissions' => $role->permissions->pluck('key')->sort()->values()->all(),
        ];
    }
}
