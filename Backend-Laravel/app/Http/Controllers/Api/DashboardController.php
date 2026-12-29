<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AttendanceRecord;
use App\Models\Department;
use App\Models\Employee;
use App\Models\LeaveRequest;
use App\Models\Role;
use App\Models\User;
use Illuminate\Database\Eloquent\Builder;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Str;

class DashboardController extends Controller
{
    public function summary(Request $request): JsonResponse
    {
        $user = $request->user();
        $employeeQuery = Employee::query();
        $scopedIds = $this->scopedEmployeeIds($user);
        $recentEmployeeQuery = clone $employeeQuery;
        $recentLeaveQuery = LeaveRequest::query();
        if ($scopedIds !== null) {
            if ($scopedIds === []) {
                $recentEmployeeQuery->whereRaw('1 = 0');
                $recentLeaveQuery->whereRaw('1 = 0');
            } else {
                $recentEmployeeQuery->whereIn('id', $scopedIds);
                $recentLeaveQuery->whereIn('employee_id', $scopedIds);
            }
        }

        $stats = Employee::query()
            ->selectRaw('status, COUNT(*) as employee_count, SUM(salary) as salary_sum')
            ->groupBy('status')
            ->get()
            ->keyBy('status');
        $departments = Department::query()
            ->withCount('employees')
            ->orderBy('name')
            ->get();
        $recentHires = $recentEmployeeQuery
            ->with(['department:id,name', 'designation:id,title', 'manager:id,first_name,last_name', 'teamLeader:id,first_name,last_name'])
            ->orderByDesc('hire_date')
            ->orderByDesc('id')
            ->limit(5)
            ->get()
            ->map(fn (Employee $employee): array => $this->employeeToApi($employee, $this->hasPermission($user, 'payroll.view')));
        $recentLeaves = $recentLeaveQuery
            ->with('employee.department')
            ->orderByDesc('created_at')
            ->orderByDesc('id')
            ->limit(5)
            ->get()
            ->map(fn (LeaveRequest $leave): array => [
                'id' => $leave->id,
                'employeeId' => $leave->employee_id,
                'employeeName' => $leave->employee ? trim($leave->employee->first_name.' '.$leave->employee->last_name) : '',
                'departmentName' => $leave->employee?->department?->name ?? '',
                'leaveType' => $leave->leave_type,
                'startDate' => $leave->start_date?->format('Y-m-d'),
                'endDate' => $leave->end_date?->format('Y-m-d'),
                'totalDays' => max(1, $leave->start_date->diffInDays($leave->end_date) + 1),
                'reason' => $leave->reason,
                'status' => $leave->status,
                'reviewedBy' => $leave->reviewed_by,
                'reviewerNote' => $leave->reviewer_note,
                'createdAtUtc' => $leave->created_at?->toISOString(),
            ]);

        return response()->json([
            'totalEmployees' => (int) $stats->sum('employee_count'),
            'activeEmployees' => (int) ($stats->get('Active')?->employee_count ?? 0),
            'totalDepartments' => $departments->count(),
            'pendingLeaveRequests' => LeaveRequest::query()->where('status', 'Pending')->count(),
            'todayPresentCount' => AttendanceRecord::query()
                ->whereDate('date', now()->utc()->toDateString())
                ->whereIn('status', ['Present', 'Remote', 'Late'])
                ->count(),
            'totalAnnualPayroll' => $this->hasPermission($user, 'payroll.view')
                ? (float) $stats->except('Inactive')->sum('salary_sum')
                : 0,
            'departmentBreakdown' => $departments->map(fn (Department $department): array => [
                'departmentId' => $department->id,
                'departmentName' => $department->name,
                'code' => $department->code,
                'employeeCount' => $department->employees_count,
                'annualBudget' => (float) $department->annual_budget,
            ]),
            'recentLeaveRequests' => $recentLeaves,
            'recentHires' => $recentHires,
        ]);
    }

    private function scopedEmployeeIds(User $user): ?array
    {
        if (in_array($user->role, ['HR', 'SuperAdmin'], true)) {
            return null;
        }
        $ownId = $user->employee_id;
        if ($ownId === null) {
            $ownId = Employee::query()->whereRaw('LOWER(email) = ?', [Str::lower(trim($user->email))])->value('id');
        }
        if (in_array($user->role, ['Manager', 'TeamLeader'], true)) {
            $departmentId = $user->department_id;
            if ($departmentId === null && $ownId !== null) {
                $departmentId = Employee::query()->whereKey($ownId)->value('department_id');
            }

            return $departmentId === null
                ? []
                : Employee::query()->where('department_id', $departmentId)->pluck('id')->map(fn ($id): int => (int) $id)->all();
        }

        return $ownId === null ? [] : [(int) $ownId];
    }

    private function hasPermission(User $user, string $permission): bool
    {
        return $user->role === 'SuperAdmin' || Role::query()
            ->where('code', $user->role)
            ->whereHas('permissions', fn (Builder $query) => $query->where('key', $permission))
            ->exists();
    }

    private function employeeToApi(Employee $employee, bool $canViewPayroll): array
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
            'address' => $address,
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
            'salary' => $canViewPayroll ? (float) $employee->salary : 0,
            'status' => $employee->status,
        ];
    }
}
