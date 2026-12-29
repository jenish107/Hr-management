<?php

namespace Tests\Feature;

use App\Models\Department;
use App\Models\Employee;
use App\Models\User;
use Database\Seeders\HrDefaultsSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Laravel\Sanctum\Sanctum;
use Tests\TestCase;

class CoreDirectoryApiTest extends TestCase
{
    use RefreshDatabase;

    public function test_hr_can_manage_departments_and_designations(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        Sanctum::actingAs($this->user('HR'));

        $department = $this->postJson('/api/departments', [
            'name' => 'People Operations',
            'code' => 'HR',
            'managerName' => 'HR Lead',
            'annualBudget' => 125000,
        ]);
        $department->assertCreated()
            ->assertJsonPath('name', 'People Operations')
            ->assertJsonPath('employeeCount', 0);

        $designation = $this->postJson('/api/designations', [
            'title' => 'HR Specialist',
            'code' => 'HR-SPEC',
            'departmentId' => $department->json('id'),
            'level' => 4,
        ]);
        $designation->assertCreated()
            ->assertJsonPath('departmentName', 'People Operations')
            ->assertJsonPath('isActive', true);

        $this->getJson('/api/designations?departmentId='.$department->json('id'))
            ->assertOk()
            ->assertJsonCount(1)
            ->assertJsonPath('0.code', 'HR-SPEC');
    }

    public function test_non_hr_users_cannot_access_department_endpoints(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        Sanctum::actingAs($this->user('Employee'));

        $this->getJson('/api/departments')->assertForbidden();
        $this->postJson('/api/departments', [
            'name' => 'Restricted',
            'code' => 'NOPE',
        ])->assertForbidden();
    }

    public function test_employee_endpoints_preserve_paging_scope_and_salary_privacy(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $hr = $this->user('HR');
        Sanctum::actingAs($hr);
        $department = Department::query()->create([
            'name' => 'Engineering',
            'code' => 'ENG',
        ]);

        $first = $this->postJson('/api/employees', $this->employeePayload($department->id, 'alice@example.com', '120000'))
            ->assertCreated()
            ->assertJsonPath('employeeCode', 'EMP-0001')
            ->assertJsonPath('salary', 120000);
        $second = $this->postJson('/api/employees', $this->employeePayload($department->id, 'bob@example.com', '90000'))
            ->assertCreated();

        $this->getJson('/api/employees?search=alice&page=1&pageSize=10')
            ->assertOk()
            ->assertJsonPath('totalCount', 1)
            ->assertJsonPath('items.0.email', 'alice@example.com');

        $employeeUser = $this->user('Employee');
        $employeeUser->forceFill([
            'employee_id' => $first->json('id'),
            'department_id' => $department->id,
        ])->save();
        Sanctum::actingAs($employeeUser);

        $this->getJson('/api/employees')
            ->assertOk()
            ->assertJsonPath('totalCount', 1)
            ->assertJsonPath('items.0.salary', 120000);
        $this->getJson('/api/employees/'.$second->json('id'))->assertForbidden();
    }

    private function employeePayload(int $departmentId, string $email, string $salary): array
    {
        return [
            'firstName' => 'Test',
            'lastName' => 'Employee',
            'email' => $email,
            'jobTitle' => 'Engineer',
            'departmentId' => $departmentId,
            'hireDate' => '2024-01-15',
            'salary' => $salary,
            'status' => 'Active',
        ];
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
}
