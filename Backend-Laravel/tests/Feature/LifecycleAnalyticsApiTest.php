<?php

namespace Tests\Feature;

use App\Models\AttendanceRecord;
use App\Models\CompanyAsset;
use App\Models\Department;
use App\Models\Employee;
use App\Models\ExpenseClaim;
use App\Models\JobOpening;
use App\Models\LeaveRequest;
use App\Models\TrainingProgram;
use App\Models\User;
use Database\Seeders\HrDefaultsSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Laravel\Sanctum\Sanctum;
use Tests\TestCase;

class LifecycleAnalyticsApiTest extends TestCase
{
    use RefreshDatabase;

    public function test_onboarding_checklist_approval_and_employee_creation(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $admin = $this->user('SuperAdmin');
        $department = $this->department();
        Sanctum::actingAs($admin);

        $created = $this->postJson('/api/onboarding', [
            'firstName' => 'Jamie',
            'lastName' => 'Morgan',
            'email' => 'jamie.morgan@example.com',
            'jobTitle' => 'Designer',
            'departmentId' => $department->id,
            'joiningDate' => now()->addDays(7)->toDateString(),
            'offeredSalary' => 84000,
        ])->assertCreated()
            ->assertJsonPath('status', 'Draft')
            ->assertJsonPath('totalTasks', 5)
            ->assertJsonPath('completionPercent', 0);
        $id = $created->json('id');

        $detail = $this->getJson('/api/onboarding/'.$id)->assertOk()
            ->assertJsonPath('record.fullName', 'Jamie Morgan')
            ->assertJsonPath('tasks.4.isRequired', false);
        $taskIds = collect($detail->json('tasks'))->pluck('id');

        $this->postJson('/api/onboarding/'.$id.'/submit-approval')->assertOk()
            ->assertJsonPath('status', 'PendingApproval');
        $this->postJson('/api/onboarding/'.$id.'/review', ['action' => 'Approved'])->assertOk()
            ->assertJsonPath('status', 'InProgress');
        $this->postJson('/api/onboarding/'.$id.'/complete-and-create-employee')
            ->assertStatus(400)
            ->assertJsonPath('message', 'There are 4 required onboarding task(s) still incomplete.');

        foreach ($taskIds as $taskId) {
            $this->patchJson("/api/onboarding/{$id}/tasks/{$taskId}", ['status' => 'Completed'])->assertOk();
        }
        $completed = $this->postJson('/api/onboarding/'.$id.'/complete-and-create-employee')
            ->assertOk()
            ->assertJsonPath('record.status', 'Completed')
            ->assertJsonPath('record.completionPercent', 100)
            ->assertJsonPath('employee.email', 'jamie.morgan@example.com')
            ->assertJsonPath('employee.status', 'Probation');

        $this->assertDatabaseHas('employees', ['id' => $completed->json('employee.id'), 'email' => 'jamie.morgan@example.com']);
    }

    public function test_offboarding_clearance_approval_deactivates_account_and_transitions_employee(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $admin = $this->user('SuperAdmin');
        $department = $this->department();
        $employee = $this->employee($department, 'Casey', 'Example', 'casey@example.com');
        $employeeUser = $this->user('Employee', 'casey@example.com');
        $employeeUser->update(['employee_id' => $employee->id]);
        $manager = $this->user('Manager', 'manager@example.com');
        Sanctum::actingAs($admin);

        $created = $this->postJson('/api/offboarding', [
            'employeeId' => $employee->id,
            'type' => 'Resignation',
            'resignationDate' => now()->toDateString(),
            'lastWorkingDay' => now()->addDays(30)->toDateString(),
            'reason' => 'Moving to a new opportunity.',
        ])->assertCreated()
            ->assertJsonPath('status', 'Draft')
            ->assertJsonPath('totalTasks', 5);
        $id = $created->json('id');
        $taskIds = collect($this->getJson('/api/offboarding/'.$id)->assertOk()->json('tasks'))->pluck('id');
        foreach ($taskIds as $taskId) {
            $this->patchJson("/api/offboarding/{$id}/tasks/{$taskId}", ['status' => 'Completed'])->assertOk();
        }

        $this->postJson('/api/offboarding/'.$id.'/submit-approval')->assertOk()
            ->assertJsonPath('status', 'PendingApproval');
        Sanctum::actingAs($manager);
        $this->postJson('/api/offboarding/'.$id.'/review', ['action' => 'Approved'])->assertOk()
            ->assertJsonPath('status', 'PendingApproval');
        Sanctum::actingAs($admin);
        $this->postJson('/api/offboarding/'.$id.'/review', ['action' => 'Approved'])->assertOk()
            ->assertJsonPath('status', 'ClearancePending');
        $this->postJson('/api/offboarding/'.$id.'/complete', ['finalSettlementStatus' => 'Paid', 'finalSettlementAmount' => 1250])
            ->assertOk()
            ->assertJsonPath('record.status', 'Completed')
            ->assertJsonPath('record.accountDeactivated', true)
            ->assertJsonPath('accountDeactivatedNow', true);

        $this->assertDatabaseHas('employees', ['id' => $employee->id, 'status' => 'Resigned']);
        $this->assertDatabaseHas('users', ['id' => $employeeUser->id, 'is_active' => false]);
    }

    public function test_analytics_aggregates_hr_data_and_hides_payroll_for_unprivileged_roles(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $department = $this->department('Finance', 'FIN', 50000);
        $employee = $this->employee($department, 'Robin', 'Lee', 'robin@example.com', 70000);
        AttendanceRecord::query()->create([
            'employee_id' => $employee->id,
            'date' => now('UTC')->toDateString(),
            'status' => 'Remote',
            'timezone' => 'UTC',
            'method' => 'Web',
        ]);
        LeaveRequest::query()->create([
            'employee_id' => $employee->id,
            'leave_type' => 'Annual',
            'start_date' => now()->toDateString(),
            'end_date' => now()->addDay()->toDateString(),
            'reason' => 'Personal leave',
            'status' => 'Pending',
        ]);
        JobOpening::query()->create(['title' => 'Analyst', 'description' => 'Role description', 'status' => 'Open']);
        TrainingProgram::query()->create([
            'title' => 'Safety basics',
            'start_date' => now()->toDateString(),
            'description' => 'Required training',
        ]);
        CompanyAsset::query()->create([
            'name' => 'Laptop',
            'serial_number' => 'HR-ANALYTICS-1',
            'purchase_date' => now()->toDateString(),
            'purchase_price' => 1000,
            'status' => 'Assigned',
            'assigned_to_employee_id' => $employee->id,
        ]);
        ExpenseClaim::query()->create([
            'employee_id' => $employee->id,
            'amount' => 125,
            'description' => 'Travel expense',
            'status' => 'Approved',
        ]);

        Sanctum::actingAs($this->user('SuperAdmin'));
        $this->getJson('/api/analytics/overview')->assertOk()
            ->assertJsonPath('totalEmployees', 1)
            ->assertJsonPath('activeEmployees', 1)
            ->assertJsonPath('totalAnnualPayroll', 70000)
            ->assertJsonPath('totalDepartments', 1)
            ->assertJsonPath('todayPresentCount', 1)
            ->assertJsonPath('pendingLeavesCount', 1)
            ->assertJsonPath('openJobsCount', 1)
            ->assertJsonPath('assignedAssetsCount', 1)
            ->assertJsonPath('approvedExpensesTotal', 125)
            ->assertJsonPath('departmentDistribution.0.annualBudget', 50000);

        $employeeRole = \App\Models\Role::query()->where('code', 'Employee')->firstOrFail();
        $employeeRole->permissions()->syncWithoutDetaching(
            [\App\Models\Permission::query()->where('key', 'employee.view_all')->value('id')],
        );
        Sanctum::actingAs($this->user('Employee', 'viewer@example.com'));
        $this->getJson('/api/analytics/overview')->assertOk()
            ->assertJsonPath('totalAnnualPayroll', null)
            ->assertJsonPath('departmentDistribution.0.annualBudget', 0);
    }

    private function user(string $role, ?string $email = null): User
    {
        return User::query()->create([
            'full_name' => "{$role} User",
            'email' => $email ?? strtolower($role).'@example.com',
            'password' => 'StrongPassword123!',
            'role' => $role,
            'is_verified' => true,
            'is_active' => true,
        ]);
    }

    private function department(string $name = 'Engineering', string $code = 'ENG', float $budget = 0): Department
    {
        return Department::query()->create([
            'name' => $name,
            'code' => $code,
            'description' => '',
            'annual_budget' => $budget,
        ]);
    }

    private function employee(Department $department, string $first, string $last, string $email, float $salary = 50000): Employee
    {
        return Employee::query()->create([
            'employee_code' => 'EMP-'.strtoupper(substr(md5($email), 0, 6)),
            'first_name' => $first,
            'last_name' => $last,
            'email' => $email,
            'job_title' => 'Specialist',
            'department_id' => $department->id,
            'hire_date' => now()->subYear()->toDateString(),
            'salary' => $salary,
            'status' => 'Active',
        ]);
    }
}
