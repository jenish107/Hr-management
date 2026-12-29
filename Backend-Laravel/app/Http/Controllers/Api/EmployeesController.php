<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use App\Models\Department;
use App\Models\Designation;
use App\Models\Employee;
use App\Models\EmployeeHistory;
use App\Models\User;
use Illuminate\Database\Eloquent\Builder;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Str;

class EmployeesController extends Controller
{
    private const STATUSES = ['Active', 'OnLeave', 'Probation', 'Resigned', 'Terminated', 'Inactive'];
    private const EMPLOYMENT_TYPES = ['FullTime', 'PartTime', 'Contract', 'Intern'];

    public function index(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'search' => ['sometimes', 'nullable', 'string', 'max:120'],
            'departmentId' => ['sometimes', 'nullable', 'integer'],
            'designationId' => ['sometimes', 'nullable', 'integer'],
            'status' => ['sometimes', 'nullable', 'string', 'in:'.implode(',', self::STATUSES)],
            'page' => ['sometimes', 'integer', 'min:1'],
            'pageSize' => ['sometimes', 'integer', 'min:1', 'max:100'],
        ]);
        $user = $request->user();
        $query = $this->filteredEmployees($user, $validated);
        $totalCount = (clone $query)->count();
        $pageSize = min(100, max(1, (int) ($validated['pageSize'] ?? 20)));
        $totalPages = max(1, (int) ceil($totalCount / $pageSize));
        $page = min(max(1, (int) ($validated['page'] ?? 1)), $totalPages);

        $employees = $query
            ->with([
                'department:id,name',
                'designation:id,title',
                'manager:id,first_name,last_name',
                'teamLeader:id,first_name,last_name',
            ])
            ->select('employees.*')
            ->selectSub(
                Employee::query()
                    ->selectRaw('COUNT(*)')
                    ->whereColumn('manager_id', 'employees.id')
                    ->orWhereColumn('team_leader_id', 'employees.id'),
                'direct_reports_count',
            )
            ->orderByDesc('employees.id')
            ->offset(($page - 1) * $pageSize)
            ->limit($pageSize)
            ->get();

        $ownEmployeeId = $this->ownEmployeeId($user);
        $canViewSalary = $this->hasPermission($user, 'employee.salary.view');

        return response()->json([
            'items' => $employees->map(fn (Employee $employee): array => $this->toApi(
                $employee,
                $canViewSalary || $employee->id === $ownEmployeeId,
            )),
            'totalCount' => $totalCount,
            'page' => $page,
            'pageSize' => $pageSize,
            'totalPages' => $totalPages,
        ]);
    }

    public function export(Request $request)
    {
        $validated = $request->validate([
            'search' => ['sometimes', 'nullable', 'string', 'max:120'],
            'departmentId' => ['sometimes', 'nullable', 'integer'],
            'designationId' => ['sometimes', 'nullable', 'integer'],
            'status' => ['sometimes', 'nullable', 'string', 'in:'.implode(',', self::STATUSES)],
        ]);
        $user = $request->user();
        $query = $this->filteredEmployees($user, $validated)
            ->with([
                'department:id,name',
                'designation:id,title',
                'manager:id,first_name,last_name',
                'teamLeader:id,first_name,last_name',
            ]);
        $canViewSalary = $this->hasPermission($user, 'employee.salary.view');
        $ownEmployeeId = $this->ownEmployeeId($user);
        $count = (clone $query)->count();
        $this->audit($request, 'employee.exported_csv', 'Employee', null, [
            'count' => $count,
            'includedSalary' => $canViewSalary,
        ]);

        $filename = 'employees-'.now()->utc()->format('Ymd').'.csv';

        return response()->streamDownload(function () use ($query, $canViewSalary, $ownEmployeeId): void {
            $stream = fopen('php://output', 'wb');
            if ($stream === false) {
                throw new \RuntimeException('Unable to open the CSV output stream.');
            }

            $header = [
                'EmployeeCode', 'FullName', 'Email', 'Phone', 'JobTitle', 'Designation',
                'Department', 'Branch', 'Manager', 'TeamLeader', 'EmploymentType', 'Country',
            ];
            if ($canViewSalary) {
                $header[] = 'Currency';
                $header[] = 'Salary';
            }
            array_push($header, 'HireDate', 'Status');
            fputcsv($stream, $header, ',', '"', '\\');

            foreach ($query->orderByDesc('employees.id')->lazyById(500, 'employees.id') as $employee) {
                $includeSalary = $canViewSalary || $employee->id === $ownEmployeeId;
                $row = [
                    $employee->employee_code,
                    trim($employee->first_name.' '.$employee->last_name),
                    $employee->email,
                    $employee->phone,
                    $employee->job_title,
                    $employee->designation?->title ?? '',
                    $employee->department?->name ?? 'Unassigned',
                    $employee->branch ?: $employee->location,
                    $employee->manager ? trim($employee->manager->first_name.' '.$employee->manager->last_name) : '',
                    $employee->teamLeader ? trim($employee->teamLeader->first_name.' '.$employee->teamLeader->last_name) : '',
                    $employee->employment_type,
                    $employee->country ?: 'United States',
                ];
                if ($canViewSalary) {
                    $row[] = $employee->payroll_currency ?: 'USD';
                    $row[] = $includeSalary ? number_format((float) $employee->salary, 2, '.', '') : '0.00';
                }
                array_push($row, $employee->hire_date?->format('Y-m-d') ?? '', $employee->status);
                fputcsv($stream, $row, ',', '"', '\\');
            }

            fclose($stream);
        }, $filename, ['Content-Type' => 'text/csv; charset=utf-8']);
    }

    public function show(Request $request, int $id): JsonResponse
    {
        $user = $request->user();
        $query = $this->scopedEmployees($user);
        $employee = $query
            ->with([
                'department:id,name',
                'designation:id,title',
                'manager:id,first_name,last_name',
                'teamLeader:id,first_name,last_name',
            ])
            ->select('employees.*')
            ->selectSub(
                Employee::query()
                    ->selectRaw('COUNT(*)')
                    ->whereColumn('manager_id', 'employees.id')
                    ->orWhereColumn('team_leader_id', 'employees.id'),
                'direct_reports_count',
            )
            ->find($id);
        if ($employee === null) {
            if (Employee::query()->whereKey($id)->exists() && ! in_array($user->role, ['HR', 'SuperAdmin'], true)) {
                return response()->json(['message' => 'This action is unauthorized.'], 403);
            }

            return response()->json(['message' => 'Not Found'], 404);
        }

        return response()->json($this->toApi(
            $employee,
            $this->hasPermission($user, 'employee.salary.view') || $employee->id === $this->ownEmployeeId($user),
        ));
    }

    public function history(Request $request, int $id): JsonResponse
    {
        $user = $request->user();
        if (! $this->scopedEmployees($user)->whereKey($id)->exists()) {
            if (Employee::query()->whereKey($id)->exists() && ! in_array($user->role, ['HR', 'SuperAdmin'], true)) {
                return response()->json(['message' => 'This action is unauthorized.'], 403);
            }
        }

        $items = EmployeeHistory::query()
            ->where('employee_id', $id)
            ->orderByDesc('timestamp_utc')
            ->orderByDesc('id')
            ->get()
            ->map(fn (EmployeeHistory $entry): array => [
                'id' => $entry->id,
                'employeeId' => $entry->employee_id,
                'eventType' => $entry->event_type,
                'summary' => $entry->summary,
                'beforeJson' => $entry->before_json,
                'afterJson' => $entry->after_json,
                'actorUserId' => $entry->actor_user_id,
                'actorEmail' => $entry->actor_email,
                'timestampUtc' => $entry->timestamp_utc?->toISOString(),
            ]);

        return response()->json($items);
    }

    public function store(Request $request): JsonResponse
    {
        $validated = $this->validatePayload($request);
        $error = $this->validateReferences($validated);
        if ($error !== null) {
            return response()->json(['message' => $error], 400);
        }
        if (Employee::query()->where('email', trim($validated['email']))->exists()) {
            return response()->json(['message' => 'An employee with this email already exists.'], 400);
        }

        $user = $request->user();
        $employee = DB::transaction(function () use ($validated, $user, $request): Employee {
            $employee = Employee::query()->create($this->databasePayload($validated, 'TEMP-'.Str::uuid()));
            $employee->forceFill(['employee_code' => 'EMP-'.str_pad((string) $employee->id, 4, '0', STR_PAD_LEFT)])->save();
            $employee->load(['department:id,name', 'designation:id,title', 'manager:id,first_name,last_name', 'teamLeader:id,first_name,last_name']);
            $this->recordHistory(
                $employee,
                'profile.created',
                "Employee profile created for {$employee->first_name} {$employee->last_name} ({$employee->employee_code}).",
                $user,
                null,
                [
                    'departmentId' => $employee->department_id,
                    'designationId' => $employee->designation_id,
                    'managerId' => $employee->manager_id,
                    'status' => $employee->status,
                ],
            );
            $this->audit($request, 'employee.created', 'Employee', (string) $employee->id, [
                'id' => $employee->id,
                'employeeCode' => $employee->employee_code,
                'email' => $employee->email,
                'departmentId' => $employee->department_id,
                'jobTitle' => $employee->job_title,
            ]);

            return $employee;
        });

        return response()->json($this->toApi($employee, true), 201);
    }

    public function update(Request $request, int $id): JsonResponse
    {
        $employee = Employee::query()->find($id);
        if ($employee === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }

        $validated = $this->validatePayload($request);
        $error = $this->validateReferences($validated, $id);
        if ($error !== null) {
            return response()->json(['message' => $error], 400);
        }
        if (Employee::query()->where('email', trim($validated['email']))->where('id', '<>', $id)->exists()) {
            return response()->json(['message' => 'Another employee already uses this email address.'], 400);
        }

        $user = $request->user();
        $updated = DB::transaction(function () use ($employee, $validated, $user, $request): Employee {
            $before = $this->toApi($employee->load(['department:id,name', 'designation:id,title', 'manager:id,first_name,last_name', 'teamLeader:id,first_name,last_name']), true);
            $employee->update($this->databasePayload($validated, $employee->employee_code, $employee));
            $employee->refresh()->load(['department:id,name', 'designation:id,title', 'manager:id,first_name,last_name', 'teamLeader:id,first_name,last_name']);
            $changed = [];
            foreach ([
                'department_id' => 'department',
                'designation_id' => 'designation',
                'manager_id' => 'manager',
                'team_leader_id' => 'team leader',
                'status' => 'status',
                'salary' => 'salary',
            ] as $field => $label) {
                if ((string) ($before[$this->camel($field)] ?? '') !== (string) ($employee->{$field} ?? '')) {
                    $changed[] = $label;
                }
            }
            $summary = count($changed) > 0
                ? 'Updated '.implode(', ', $changed).'.'
                : 'Updated employee profile details.';
            $this->recordHistory($employee, 'profile.updated', $summary, $user, [
                'departmentId' => $before['departmentId'],
                'designationId' => $before['designationId'],
                'managerId' => $before['managerId'],
                'teamLeaderId' => $before['teamLeaderId'],
                'status' => $before['status'],
            ], [
                'departmentId' => $employee->department_id,
                'designationId' => $employee->designation_id,
                'managerId' => $employee->manager_id,
                'teamLeaderId' => $employee->team_leader_id,
                'status' => $employee->status,
            ]);
            $this->audit($request, 'employee.updated', 'Employee', (string) $employee->id, [
                'email' => $before['email'],
                'departmentId' => $before['departmentId'],
                'jobTitle' => $before['jobTitle'],
                'salary' => $before['salary'],
                'status' => $before['status'],
            ], [
                'email' => $employee->email,
                'departmentId' => $employee->department_id,
                'jobTitle' => $employee->job_title,
                'salary' => $employee->salary,
                'status' => $employee->status,
            ]);

            return $employee;
        });

        return response()->json($this->toApi($updated, true));
    }

    public function lifecycle(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'action' => ['required', 'string', 'in:Confirm,Resign,Terminate,Activate,Deactivate'],
            'effectiveDate' => ['sometimes', 'nullable', 'date'],
            'reason' => ['sometimes', 'nullable', 'string', 'max:300'],
        ]);
        $employee = Employee::query()->with(['department:id,name', 'designation:id,title', 'manager:id,first_name,last_name', 'teamLeader:id,first_name,last_name'])->find($id);
        if ($employee === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }

        $effectiveDate = $validated['effectiveDate'] ?? now()->utc()->toDateString();
        $before = [
            'status' => $employee->status,
            'confirmationDate' => $employee->confirmation_date?->format('Y-m-d'),
            'resignationDate' => $employee->resignation_date?->format('Y-m-d'),
            'terminationDate' => $employee->termination_date?->format('Y-m-d'),
            'exitReason' => $employee->exit_reason,
        ];
        $changes = match ($validated['action']) {
            'Confirm' => ['status' => 'Active', 'confirmation_date' => $effectiveDate],
            'Resign' => ['status' => 'Resigned', 'resignation_date' => $effectiveDate, 'exit_reason' => trim($validated['reason'] ?? '')],
            'Terminate' => ['status' => 'Terminated', 'termination_date' => $effectiveDate, 'exit_reason' => trim($validated['reason'] ?? '')],
            'Activate' => ['status' => 'Active'],
            'Deactivate' => ['status' => 'Inactive', 'exit_reason' => trim($validated['reason'] ?? '')],
        };
        $employee->update($changes);
        $employee->refresh()->load(['department:id,name', 'designation:id,title', 'manager:id,first_name,last_name', 'teamLeader:id,first_name,last_name']);
        $summary = match ($validated['action']) {
            'Confirm' => "Employee confirmed effective {$effectiveDate}.",
            'Resign' => "Employee marked as Resigned effective {$effectiveDate}.",
            'Terminate' => "Employee terminated effective {$effectiveDate}.",
            'Activate' => "Employee reactivated effective {$effectiveDate}.",
            'Deactivate' => "Employee deactivated effective {$effectiveDate}.",
        };
        $this->recordHistory(
            $employee,
            'lifecycle.'.strtolower($validated['action']),
            $summary,
            $request->user(),
            $before,
            [
                'status' => $employee->status,
                'confirmationDate' => $employee->confirmation_date?->format('Y-m-d'),
                'resignationDate' => $employee->resignation_date?->format('Y-m-d'),
                'terminationDate' => $employee->termination_date?->format('Y-m-d'),
                'exitReason' => $employee->exit_reason,
            ],
        );
        $this->audit($request, 'employee.lifecycle.'.strtolower($validated['action']), 'Employee', (string) $employee->id, null, [
            'status' => $employee->status,
            'effectiveDate' => $effectiveDate,
            'reason' => $validated['reason'] ?? null,
        ]);

        return response()->json($this->toApi($employee, true));
    }

    public function destroy(Request $request, int $id): JsonResponse
    {
        $employee = Employee::query()->find($id);
        if ($employee === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }

        $employee->update(['status' => 'Inactive']);
        $this->recordHistory($employee, 'profile.archived', 'Employee archived (status set to Inactive).', $request->user());
        $this->audit($request, 'employee.archived', 'Employee', (string) $employee->id, null, ['status' => 'Inactive'], 'Employee soft-archived to preserve historical records.');

        return response()->json(status: 204);
    }

    private function validatePayload(Request $request): array
    {
        return $request->validate([
            'firstName' => ['required', 'string', 'max:60'],
            'lastName' => ['required', 'string', 'max:60'],
            'email' => ['required', 'email', 'max:120'],
            'personalEmail' => ['sometimes', 'nullable', 'string', 'max:120'],
            'phone' => ['sometimes', 'nullable', 'string', 'max:32'],
            'dateOfBirth' => ['sometimes', 'nullable', 'date'],
            'gender' => ['sometimes', 'nullable', 'string', 'max:32'],
            'profileImageUrl' => ['sometimes', 'nullable', 'string', 'max:300'],
            'address' => ['sometimes', 'nullable', 'array'],
            'address.line1' => ['sometimes', 'nullable', 'string', 'max:160'],
            'address.line2' => ['sometimes', 'nullable', 'string', 'max:160'],
            'address.city' => ['sometimes', 'nullable', 'string', 'max:80'],
            'address.state' => ['sometimes', 'nullable', 'string', 'max:80'],
            'address.country' => ['sometimes', 'nullable', 'string', 'max:80'],
            'address.postalCode' => ['sometimes', 'nullable', 'string', 'max:24'],
            'emergencyContacts' => ['sometimes', 'nullable', 'array'],
            'emergencyContacts.*.name' => ['required_with:emergencyContacts', 'string', 'max:80'],
            'emergencyContacts.*.relationship' => ['sometimes', 'nullable', 'string', 'max:60'],
            'emergencyContacts.*.phone' => ['required_with:emergencyContacts', 'string', 'max:32'],
            'emergencyContacts.*.email' => ['sometimes', 'nullable', 'string', 'max:120'],
            'jobTitle' => ['required', 'string', 'max:80'],
            'departmentId' => ['required', 'integer'],
            'designationId' => ['sometimes', 'nullable', 'integer'],
            'teamName' => ['sometimes', 'nullable', 'string', 'max:80'],
            'branch' => ['sometimes', 'nullable', 'string', 'max:80'],
            'managerId' => ['sometimes', 'nullable', 'integer'],
            'teamLeaderId' => ['sometimes', 'nullable', 'integer'],
            'employmentType' => ['sometimes', 'string', 'in:'.implode(',', self::EMPLOYMENT_TYPES)],
            'location' => ['sometimes', 'nullable', 'string', 'max:80'],
            'country' => ['sometimes', 'nullable', 'string', 'max:80'],
            'payrollCurrency' => ['sometimes', 'nullable', 'string', 'max:8'],
            'hireDate' => ['sometimes', 'nullable', 'date'],
            'probationEndDate' => ['sometimes', 'nullable', 'date'],
            'confirmationDate' => ['sometimes', 'nullable', 'date'],
            'salary' => ['sometimes', 'numeric', 'min:0', 'max:10000000'],
            'status' => ['sometimes', 'string', 'in:'.implode(',', self::STATUSES)],
        ]);
    }

    private function validateReferences(array $data, ?int $employeeId = null): ?string
    {
        if (! Department::query()->whereKey($data['departmentId'])->exists()) {
            return 'Selected department does not exist.';
        }
        if (! empty($data['designationId']) && ! Designation::query()->whereKey($data['designationId'])->exists()) {
            return 'Selected designation does not exist.';
        }
        foreach (['managerId' => 'Manager', 'teamLeaderId' => 'Team Leader'] as $field => $label) {
            if (empty($data[$field])) {
                continue;
            }
            if (($employeeId !== null && (int) $data[$field] === $employeeId) || ! Employee::query()->whereKey($data[$field])->exists()) {
                return "{$label} must be a valid different employee.";
            }
        }

        return null;
    }

    private function databasePayload(array $data, string $employeeCode, ?Employee $existing = null): array
    {
        return [
            'employee_code' => $employeeCode,
            'first_name' => trim($data['firstName']),
            'last_name' => trim($data['lastName']),
            'email' => trim($data['email']),
            'personal_email' => trim($data['personalEmail'] ?? ''),
            'phone' => trim($data['phone'] ?? ''),
            'date_of_birth' => $data['dateOfBirth'] ?? null,
            'gender' => trim($data['gender'] ?? ''),
            'profile_image_url' => trim($data['profileImageUrl'] ?? ''),
            'address' => $data['address'] ?? $existing?->address ?? [
                'line1' => '', 'line2' => '', 'city' => '', 'state' => '', 'country' => '', 'postalCode' => '',
            ],
            'emergency_contacts' => $data['emergencyContacts'] ?? $existing?->emergency_contacts ?? [],
            'job_title' => trim($data['jobTitle']),
            'department_id' => $data['departmentId'],
            'designation_id' => $data['designationId'] ?? null,
            'team_name' => trim($data['teamName'] ?? ''),
            'branch' => trim($data['branch'] ?? '') ?: ($existing?->branch ?: 'Headquarters'),
            'manager_id' => $data['managerId'] ?? null,
            'team_leader_id' => $data['teamLeaderId'] ?? null,
            'employment_type' => $data['employmentType'] ?? $existing?->employment_type ?? 'FullTime',
            'location' => trim($data['location'] ?? '') ?: 'Headquarters',
            'country' => trim($data['country'] ?? '') ?: ($existing?->country ?: 'United States'),
            'payroll_currency' => strtoupper(trim($data['payrollCurrency'] ?? '') ?: ($existing?->payroll_currency ?: 'USD')),
            'hire_date' => $data['hireDate'] ?? $existing?->hire_date?->format('Y-m-d') ?? now()->toDateString(),
            'probation_end_date' => $data['probationEndDate'] ?? null,
            'confirmation_date' => $data['confirmationDate'] ?? null,
            'salary' => $data['salary'] ?? 0,
            'status' => $data['status'] ?? $existing?->status ?? 'Active',
        ];
    }

    private function filteredEmployees(User $user, array $filters): Builder
    {
        $query = $this->scopedEmployees($user);
        if (! empty($filters['departmentId'])) {
            $query->where('department_id', $filters['departmentId']);
        }
        if (! empty($filters['designationId'])) {
            $query->where('designation_id', $filters['designationId']);
        }
        if (! empty($filters['status'])) {
            $query->where('status', $filters['status']);
        }
        if (! empty($filters['search'])) {
            $term = '%'.str_replace(['!', '%', '_'], ['!!', '!%', '!_'], trim($filters['search'])).'%';
            $query->where(function (Builder $search) use ($term): void {
                foreach (['first_name', 'last_name', 'email', 'employee_code', 'job_title'] as $column) {
                    $search->orWhereRaw("LOWER({$column}) LIKE LOWER(?) ESCAPE '!'", [$term]);
                }
            });
        }

        return $query;
    }

    private function scopedEmployees(User $user): Builder
    {
        $query = Employee::query();
        if (in_array($user->role, ['HR', 'SuperAdmin'], true)) {
            return $query;
        }

        $ownId = $this->ownEmployeeId($user);
        if (in_array($user->role, ['Manager', 'TeamLeader'], true)) {
            $departmentId = $user->department_id;
            if ($departmentId === null && $ownId !== null) {
                $departmentId = Employee::query()->whereKey($ownId)->value('department_id');
            }
            return $departmentId === null
                ? $query->whereRaw('1 = 0')
                : $query->where('department_id', $departmentId);
        }

        return $ownId === null
            ? $query->whereRaw('1 = 0')
            : $query->whereKey($ownId);
    }

    private function ownEmployeeId(User $user): ?int
    {
        if ($user->employee_id !== null) {
            return (int) $user->employee_id;
        }

        $id = Employee::query()
            ->whereRaw('LOWER(email) = ?', [Str::lower(trim($user->email))])
            ->value('id');

        return $id === null ? null : (int) $id;
    }

    private function hasPermission(User $user, string $permission): bool
    {
        return $user->role === 'SuperAdmin' || \App\Models\Role::query()
            ->where('code', $user->role)
            ->whereHas('permissions', fn (Builder $query) => $query->where('key', $permission))
            ->exists();
    }

    private function toApi(Employee $employee, bool $includeSalary): array
    {
        $address = $employee->address ?? [];

        return [
            'id' => $employee->id,
            'employeeCode' => $employee->employee_code,
            'firstName' => $employee->first_name,
            'lastName' => $employee->last_name,
            'fullName' => trim($employee->first_name.' '.$employee->last_name),
            'email' => $employee->email,
            'personalEmail' => $employee->personal_email ?? '',
            'phone' => $employee->phone ?? '',
            'dateOfBirth' => $employee->date_of_birth?->format('Y-m-d'),
            'gender' => $employee->gender ?? '',
            'profileImageUrl' => $employee->profile_image_url ?? '',
            'address' => [
                'line1' => $address['line1'] ?? '',
                'line2' => $address['line2'] ?? '',
                'city' => $address['city'] ?? '',
                'state' => $address['state'] ?? '',
                'country' => $address['country'] ?? '',
                'postalCode' => $address['postalCode'] ?? '',
            ],
            'emergencyContacts' => $employee->emergency_contacts ?? [],
            'jobTitle' => $employee->job_title,
            'departmentId' => $employee->department_id,
            'departmentName' => $employee->department?->name ?? 'Unassigned',
            'designationId' => $employee->designation_id,
            'designationTitle' => $employee->designation?->title,
            'teamName' => $employee->team_name ?? '',
            'branch' => $employee->branch ?: $employee->location,
            'managerId' => $employee->manager_id,
            'managerName' => $employee->manager ? trim($employee->manager->first_name.' '.$employee->manager->last_name) : null,
            'teamLeaderId' => $employee->team_leader_id,
            'teamLeaderName' => $employee->teamLeader ? trim($employee->teamLeader->first_name.' '.$employee->teamLeader->last_name) : null,
            'directReportsCount' => (int) ($employee->direct_reports_count ?? 0),
            'employmentType' => $employee->employment_type,
            'location' => $employee->location,
            'country' => $employee->country ?: 'United States',
            'payrollCurrency' => $employee->payroll_currency ?: 'USD',
            'hireDate' => $employee->hire_date?->format('Y-m-d'),
            'probationEndDate' => $employee->probation_end_date?->format('Y-m-d'),
            'confirmationDate' => $employee->confirmation_date?->format('Y-m-d'),
            'resignationDate' => $employee->resignation_date?->format('Y-m-d'),
            'terminationDate' => $employee->termination_date?->format('Y-m-d'),
            'exitReason' => $employee->exit_reason,
            'salary' => $includeSalary ? (float) $employee->salary : 0,
            'status' => $employee->status,
        ];
    }

    private function recordHistory(Employee $employee, string $event, string $summary, User $user, ?array $before = null, ?array $after = null): void
    {
        EmployeeHistory::query()->create([
            'employee_id' => $employee->id,
            'event_type' => $event,
            'summary' => $summary,
            'before_json' => $before === null ? null : json_encode($before, JSON_THROW_ON_ERROR),
            'after_json' => $after === null ? null : json_encode($after, JSON_THROW_ON_ERROR),
            'actor_user_id' => $user->id,
            'actor_email' => $user->email,
            'timestamp_utc' => now(),
        ]);
    }

    private function audit(Request $request, string $action, string $entityType, ?string $entityId, ?array $before = null, ?array $after = null, ?string $notes = null): void
    {
        $user = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $user?->id,
            'actor_email' => $user?->email ?? 'system',
            'actor_role' => $user?->role ?? 'unknown',
            'action' => $action,
            'module' => 'Employees',
            'entity_type' => $entityType,
            'entity_id' => $entityId,
            'before_json' => $before === null ? null : json_encode($before, JSON_THROW_ON_ERROR),
            'after_json' => $after === null ? null : json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'notes' => $notes,
            'timestamp_utc' => now(),
        ]);
    }

    private function camel(string $value): string
    {
        return lcfirst(str_replace(' ', '', ucwords(str_replace('_', ' ', $value))));
    }
}
