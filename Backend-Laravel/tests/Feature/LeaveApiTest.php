<?php

namespace Tests\Feature;

use App\Models\Department;
use App\Models\Employee;
use App\Models\LeaveBalance;
use App\Models\LeaveTypeDefinition;
use App\Models\User;
use Database\Seeders\HrDefaultsSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Laravel\Sanctum\Sanctum;
use Tests\TestCase;

class LeaveApiTest extends TestCase
{
    use RefreshDatabase;

    public function test_leave_application_reserves_and_finalizes_paid_balance(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $employeeUser = $this->user('Employee');
        $employee = $this->employee();
        $employeeUser->forceFill([
            'employee_id' => $employee->id,
            'department_id' => $employee->department_id,
        ])->save();
        Sanctum::actingAs($employeeUser);

        $leaveType = LeaveTypeDefinition::query()->where('code', 'ANNUAL')->firstOrFail();
        $day = now()->utc()->addDays(10)->startOfDay();
        while (! in_array($day->format('l'), ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'], true)) {
            $day = $day->addDay();
        }

        $response = $this->postJson('/api/leaves/apply', [
            'employeeId' => $employee->id,
            'leaveTypeId' => $leaveType->id,
            'leaveType' => 'Annual',
            'startDate' => $day->toDateString(),
            'endDate' => $day->toDateString(),
            'reason' => 'Personal appointment',
        ]);
        $response->assertOk()
            ->assertJsonPath('status', 'Pending')
            ->assertJsonPath('calculatedDays', 1);
        $this->assertDatabaseHas('leave_balances', [
            'employee_id' => $employee->id,
            'leave_type_id' => $leaveType->id,
            'pending_days' => 1,
        ]);

        Sanctum::actingAs($this->user('HR'));
        $reviewed = $this->patchJson('/api/leaves/'.$response->json('id').'/review', [
            'status' => 'Approved',
            'reviewedBy' => 'HR Admin',
            'reviewerNote' => 'Approved.',
        ]);
        $reviewed->assertOk()->assertJsonPath('status', 'Approved');
        $this->assertDatabaseHas('leave_balances', [
            'employee_id' => $employee->id,
            'leave_type_id' => $leaveType->id,
            'used_days' => 1,
            'pending_days' => 0,
        ]);

        $this->getJson('/api/leaves/types')->assertOk()->assertJsonCount(5);
        $this->assertSame(1, LeaveBalance::query()->count());
    }

    private function user(string $role): User
    {
        return User::query()->create([
            'full_name' => "{$role} User",
            'email' => strtolower($role).'@example.com',
            'password' => 'StrongPassword123!',
            'role' => $role,
            'is_verified' => true,
            'is_active' => true,
        ]);
    }

    private function employee(): Employee
    {
        $department = Department::query()->create(['name' => 'Engineering', 'code' => 'ENG']);

        return Employee::query()->create([
            'employee_code' => 'EMP-0001',
            'first_name' => 'Test',
            'last_name' => 'Employee',
            'email' => 'employee@example.com',
            'job_title' => 'Engineer',
            'department_id' => $department->id,
            'employment_type' => 'FullTime',
            'location' => 'Headquarters',
            'country' => 'United States',
            'payroll_currency' => 'USD',
            'hire_date' => now()->toDateString(),
            'salary' => 80000,
            'status' => 'Active',
        ]);
    }
}
