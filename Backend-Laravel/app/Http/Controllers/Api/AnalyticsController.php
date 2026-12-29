<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AttendanceRecord;
use App\Models\CandidateRecord;
use App\Models\CompanyAsset;
use App\Models\Department;
use App\Models\Employee;
use App\Models\ExpenseClaim;
use App\Models\JobOpening;
use App\Models\LeaveRequest;
use App\Models\Role;
use App\Models\TrainingEnrollment;
use App\Models\TrainingProgram;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
class AnalyticsController extends Controller
{
    public function overview(Request $request): JsonResponse
    {
        $canViewPayroll = $request->user()->role === 'SuperAdmin' || Role::query()
            ->where('code', $request->user()->role)
            ->whereHas('permissions', fn ($query) => $query->where('key', 'payroll.view'))
            ->exists();
        $employees = Employee::query();
        $departments = Department::query()->orderBy('name')->get();
        $countsByDepartment = Employee::query()
            ->select('department_id')
            ->selectRaw('COUNT(*) AS employee_count')
            ->groupBy('department_id')
            ->pluck('employee_count', 'department_id');
        $distribution = $departments->map(fn (Department $department): array => [
            'departmentId' => $department->id,
            'departmentName' => $department->name,
            'code' => $department->code,
            'employeeCount' => (int) $countsByDepartment->get($department->id, 0),
            'annualBudget' => $canViewPayroll ? (float) $department->annual_budget : 0,
        ])->values();
        $today = now('UTC')->toDateString();
        $pipeline = CandidateRecord::query()
            ->select('stage')
            ->selectRaw('COUNT(*) AS candidate_count')
            ->groupBy('stage')
            ->pluck('candidate_count', 'stage')
            ->map(fn ($count): int => (int) $count)
            ->all();

        return response()->json([
            'totalEmployees' => (clone $employees)->count(),
            'activeEmployees' => (clone $employees)->where('status', 'Active')->count(),
            'onLeaveEmployees' => (clone $employees)->where('status', 'OnLeave')->count(),
            'probationEmployees' => (clone $employees)->where('status', 'Probation')->count(),
            'totalDepartments' => $departments->count(),
            'todayPresentCount' => AttendanceRecord::query()
                ->whereDate('date', $today)
                ->whereIn('status', ['Present', 'Remote', 'Late'])->count(),
            'pendingLeavesCount' => LeaveRequest::query()->where('status', 'Pending')->count(),
            'approvedLeavesCount' => LeaveRequest::query()->where('status', 'Approved')->count(),
            'totalAnnualPayroll' => $canViewPayroll
                ? (float) (clone $employees)->where('status', '!=', 'Inactive')->sum('salary')
                : null,
            'openJobsCount' => JobOpening::query()->where('status', 'Open')->count(),
            'totalCandidatesCount' => CandidateRecord::query()->count(),
            'trainingProgramsCount' => TrainingProgram::query()->count(),
            'completedTrainingsCount' => TrainingEnrollment::query()->where('status', 'Completed')->count(),
            'totalAssetsCount' => CompanyAsset::query()->count(),
            'assignedAssetsCount' => CompanyAsset::query()->where('status', 'Assigned')->count(),
            'pendingExpensesCount' => ExpenseClaim::query()->where('status', 'Pending')->count(),
            'approvedExpensesTotal' => (float) ExpenseClaim::query()->whereIn('status', ['Approved', 'Reimbursed'])->sum('amount'),
            'departmentDistribution' => $distribution,
            'recruitmentPipeline' => $pipeline,
        ]);
    }
}
