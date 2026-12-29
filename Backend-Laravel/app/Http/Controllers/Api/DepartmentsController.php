<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use App\Models\Department;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;

class DepartmentsController extends Controller
{
    public function index(): JsonResponse
    {
        $departments = Department::query()
            ->withCount('employees')
            ->orderBy('name')
            ->get()
            ->map(fn (Department $department): array => $this->toApi($department));

        return response()->json($departments);
    }

    public function show(int $id): JsonResponse
    {
        $department = Department::query()->withCount('employees')->find($id);
        if ($department === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }

        return response()->json($this->toApi($department));
    }

    public function store(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'name' => ['required', 'string', 'max:120'],
            'code' => ['required', 'string', 'max:32'],
            'description' => ['sometimes', 'nullable', 'string'],
            'managerName' => ['sometimes', 'nullable', 'string', 'max:120'],
            'annualBudget' => ['sometimes', 'numeric', 'min:0', 'max:999999999999.99'],
        ]);
        if (Department::query()->where('code', $validated['code'])->exists()) {
            return response()->json(['message' => 'A department with this code already exists.'], 409);
        }

        $department = Department::query()->create([
            'name' => trim($validated['name']),
            'code' => trim($validated['code']),
            'description' => $validated['description'] ?? '',
            'manager_name' => $validated['managerName'] ?? '',
            'annual_budget' => $validated['annualBudget'] ?? 0,
        ]);
        $department->loadCount('employees');
        $this->audit($request, 'department.created', $department, null, $this->toApi($department));

        return response()->json($this->toApi($department), 201);
    }

    public function update(Request $request, int $id): JsonResponse
    {
        $department = Department::query()->find($id);
        if ($department === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }

        $validated = $request->validate([
            'name' => ['required', 'string', 'max:120'],
            'code' => ['required', 'string', 'max:32'],
            'description' => ['sometimes', 'nullable', 'string'],
            'managerName' => ['sometimes', 'nullable', 'string', 'max:120'],
            'annualBudget' => ['sometimes', 'numeric', 'min:0', 'max:999999999999.99'],
        ]);
        if (Department::query()->where('code', $validated['code'])->where('id', '<>', $id)->exists()) {
            return response()->json(['message' => 'A department with this code already exists.'], 409);
        }

        $before = $this->toApi($department);
        $department->update([
            'name' => trim($validated['name']),
            'code' => trim($validated['code']),
            'description' => $validated['description'] ?? '',
            'manager_name' => $validated['managerName'] ?? '',
            'annual_budget' => $validated['annualBudget'] ?? 0,
        ]);
        $department->loadCount('employees');
        $this->audit($request, 'department.updated', $department, $before, $this->toApi($department));

        return response()->json($this->toApi($department));
    }

    public function destroy(Request $request, int $id): JsonResponse
    {
        $department = Department::query()->withCount('employees')->find($id);
        if ($department === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        if ($department->employees_count > 0) {
            return response()->json(['message' => 'Department cannot be deleted while employees are assigned to it.'], 409);
        }

        $before = $this->toApi($department);
        $department->delete();
        $this->audit($request, 'department.deleted', $department, $before, null);

        return response()->json(status: 204);
    }

    private function toApi(Department $department): array
    {
        return [
            'id' => $department->id,
            'name' => $department->name,
            'code' => $department->code,
            'description' => $department->description ?? '',
            'managerName' => $department->manager_name ?? '',
            'annualBudget' => (float) $department->annual_budget,
            'employeeCount' => $department->employees_count ?? $department->employees()->count(),
        ];
    }

    private function audit(Request $request, string $action, Department $department, ?array $before, ?array $after): void
    {
        $user = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $user?->id,
            'actor_email' => $user?->email ?? 'system',
            'actor_role' => $user?->role ?? 'unknown',
            'action' => $action,
            'module' => 'Departments',
            'entity_type' => 'Department',
            'entity_id' => (string) $department->id,
            'before_json' => $before === null ? null : json_encode($before, JSON_THROW_ON_ERROR),
            'after_json' => $after === null ? null : json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'timestamp_utc' => now(),
        ]);
    }
}
