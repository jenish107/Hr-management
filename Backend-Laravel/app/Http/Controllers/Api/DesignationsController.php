<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use App\Models\Designation;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;

class DesignationsController extends Controller
{
    public function index(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'departmentId' => ['sometimes', 'nullable', 'integer', 'exists:departments,id'],
        ]);

        $designations = Designation::query()
            ->with('department:id,name')
            ->withCount('employees')
            ->when(isset($validated['departmentId']), fn ($query) => $query->where('department_id', $validated['departmentId']))
            ->orderBy('level', 'desc')
            ->orderBy('title')
            ->get()
            ->map(fn (Designation $designation): array => $this->toApi($designation));

        return response()->json($designations);
    }

    public function show(int $id): JsonResponse
    {
        $designation = Designation::query()->with('department:id,name')->withCount('employees')->find($id);
        if ($designation === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }

        return response()->json($this->toApi($designation));
    }

    public function store(Request $request): JsonResponse
    {
        $validated = $this->validatePayload($request);
        if (Designation::query()->where('code', $validated['code'])->exists()) {
            return response()->json(['message' => 'A designation with this code already exists.'], 409);
        }

        $designation = Designation::query()->create($this->toDatabase($validated));
        $designation->load('department:id,name')->loadCount('employees');
        $this->audit($request, 'designation.created', $designation, null, $this->toApi($designation));

        return response()->json($this->toApi($designation), 201);
    }

    public function update(Request $request, int $id): JsonResponse
    {
        $designation = Designation::query()->find($id);
        if ($designation === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }

        $validated = $this->validatePayload($request);
        if (Designation::query()->where('code', $validated['code'])->where('id', '<>', $id)->exists()) {
            return response()->json(['message' => 'A designation with this code already exists.'], 409);
        }

        $before = $this->toApi($designation->load('department:id,name')->loadCount('employees'));
        $designation->update($this->toDatabase($validated));
        $designation->load('department:id,name')->loadCount('employees');
        $this->audit($request, 'designation.updated', $designation, $before, $this->toApi($designation));

        return response()->json($this->toApi($designation));
    }

    public function destroy(Request $request, int $id): JsonResponse
    {
        $designation = Designation::query()->with('department:id,name')->withCount('employees')->find($id);
        if ($designation === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        if ($designation->employees_count > 0) {
            return response()->json(['message' => 'Designation cannot be deleted while employees are assigned to it.'], 409);
        }

        $before = $this->toApi($designation);
        $designation->delete();
        $this->audit($request, 'designation.deleted', $designation, $before, null);

        return response()->json(status: 204);
    }

    private function validatePayload(Request $request): array
    {
        return $request->validate([
            'title' => ['required', 'string', 'max:120'],
            'code' => ['required', 'string', 'max:32'],
            'departmentId' => ['sometimes', 'nullable', 'integer', 'exists:departments,id'],
            'level' => ['sometimes', 'integer', 'min:1', 'max:65535'],
            'description' => ['sometimes', 'nullable', 'string'],
            'isActive' => ['sometimes', 'boolean'],
        ]);
    }

    private function toDatabase(array $validated): array
    {
        return [
            'title' => trim($validated['title']),
            'code' => trim($validated['code']),
            'department_id' => $validated['departmentId'] ?? null,
            'level' => $validated['level'] ?? 1,
            'description' => $validated['description'] ?? '',
            'is_active' => $validated['isActive'] ?? true,
        ];
    }

    private function toApi(Designation $designation): array
    {
        return [
            'id' => $designation->id,
            'title' => $designation->title,
            'code' => $designation->code,
            'departmentId' => $designation->department_id,
            'level' => $designation->level,
            'description' => $designation->description ?? '',
            'isActive' => $designation->is_active,
            'departmentName' => $designation->department?->name,
            'employeeCount' => $designation->employees_count ?? $designation->employees()->count(),
        ];
    }

    private function audit(Request $request, string $action, Designation $designation, ?array $before, ?array $after): void
    {
        $user = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $user?->id,
            'actor_email' => $user?->email ?? 'system',
            'actor_role' => $user?->role ?? 'unknown',
            'action' => $action,
            'module' => 'Employees',
            'entity_type' => 'Designation',
            'entity_id' => (string) $designation->id,
            'before_json' => $before === null ? null : json_encode($before, JSON_THROW_ON_ERROR),
            'after_json' => $after === null ? null : json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'timestamp_utc' => now(),
        ]);
    }
}
