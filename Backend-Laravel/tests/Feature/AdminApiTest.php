<?php

namespace Tests\Feature;

use App\Models\Role;
use App\Models\User;
use App\Models\ApprovalInstance;
use App\Models\ApprovalWorkflow;
use App\Models\Department;
use App\Models\Employee;
use Database\Seeders\HrDefaultsSeeder;
use Illuminate\Http\UploadedFile;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Illuminate\Support\Facades\Storage;
use Laravel\Sanctum\Sanctum;
use Tests\TestCase;

class AdminApiTest extends TestCase
{
    use RefreshDatabase;

    public function test_admin_settings_dashboard_roles_and_audit_contracts(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $admin = $this->user('SuperAdmin');
        Sanctum::actingAs($admin);

        $this->getJson('/api/settings/company')
            ->assertOk()
            ->assertJsonPath('companyName', 'PeoplePulse HR')
            ->assertJsonPath('attendance.workStartTime', '09:00');

        $this->putJson('/api/settings/company', [
            'companyName' => 'PeoplePulse Group',
            'defaultTimezone' => 'America/New_York',
            'defaultCurrency' => 'USD',
            'workingDays' => ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'],
            'attendance' => ['workStartTime' => '08:30', 'gracePeriodMinutes' => 10],
            'payroll' => ['defaultPayFrequency' => 'Monthly', 'payDayOfMonth' => 25],
        ])->assertOk()
            ->assertJsonPath('companyName', 'PeoplePulse Group')
            ->assertJsonPath('attendance.workStartTime', '08:30')
            ->assertJsonPath('payroll.payDayOfMonth', 25);

        $this->getJson('/api/settings/company/public')
            ->assertOk()
            ->assertJsonPath('companyName', 'PeoplePulse Group')
            ->assertJsonMissingPath('payroll');

        $this->getJson('/api/dashboard')
            ->assertOk()
            ->assertJsonPath('totalEmployees', 0)
            ->assertJsonPath('totalDepartments', 0)
            ->assertJsonPath('recentHires', []);

        $employeeRole = Role::query()->where('code', 'Employee')->firstOrFail();
        $this->putJson('/api/roles/'.$employeeRole->id.'/permissions', [
            'permissions' => ['employee.view'],
        ])->assertOk()->assertJsonPath('permissions', ['employee.view']);
        $this->getJson('/api/roles/permissions')->assertOk()->assertJsonFragment(['key' => 'employee.view']);
        $this->getJson('/api/audit-logs?page=1&pageSize=10')
            ->assertOk()
            ->assertJsonPath('page', 1)
            ->assertJsonPath('items.0.action', 'role.permissions_updated');
    }

    public function test_user_role_and_status_changes_protect_super_admin_and_self(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $admin = $this->user('HR');
        $target = $this->user('Employee');
        Sanctum::actingAs($admin);

        $this->patchJson('/api/users/'.$target->id.'/role', ['role' => 'Manager'])
            ->assertOk()
            ->assertJsonPath('role', 'Manager');
        $this->patchJson('/api/users/'.$admin->id.'/status', ['isActive' => false])
            ->assertBadRequest()
            ->assertJsonPath('message', 'You cannot deactivate your own account.');
        $this->patchJson('/api/users/'.$target->id.'/status', ['isActive' => false])
            ->assertOk()
            ->assertJsonPath('isActive', false);
        $this->assertDatabaseHas('users', ['id' => $target->id, 'is_active' => false]);
    }

    public function test_workflow_catalog_and_sequential_approval_actions(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $admin = $this->user('SuperAdmin');
        Sanctum::actingAs($admin);

        $this->getJson('/api/workflows?module=Leave')
            ->assertOk()
            ->assertJsonPath('0.module', 'Leave')
            ->assertJsonPath('0.steps.0.approverRole', 'TeamLeader');

        $workflow = ApprovalWorkflow::query()->where('module', 'Leave')->firstOrFail();
        $instance = ApprovalInstance::query()->create([
            'workflow_id' => $workflow->id,
            'workflow_name_snapshot' => $workflow->name,
            'module' => 'Leave',
            'entity_type' => 'LeaveRequest',
            'entity_id' => 999,
            'requester_user_id' => $admin->id,
            'current_step_order' => 1,
            'status' => 'Pending',
            'step_snapshots' => [
                [
                    'stepOrder' => 1, 'name' => 'First Review', 'approverType' => 'Role',
                    'approverRole' => 'Manager', 'approverUserId' => null, 'isParallel' => false,
                    'isRequired' => true, 'stepStatus' => 'Pending', 'approvedByUserIds' => [],
                    'completedAtUtc' => null,
                ],
                [
                    'stepOrder' => 2, 'name' => 'Final Review', 'approverType' => 'Role',
                    'approverRole' => 'HR', 'approverUserId' => null, 'isParallel' => false,
                    'isRequired' => true, 'stepStatus' => 'Pending', 'approvedByUserIds' => [],
                    'completedAtUtc' => null,
                ],
            ],
        ]);

        $this->postJson('/api/workflows/instances/'.$instance->id.'/action', [
            'action' => 'Approved',
            'comment' => 'Reviewed',
        ])->assertOk()
            ->assertJsonPath('currentStepOrder', 2)
            ->assertJsonPath('status', 'Pending');

        $this->getJson('/api/workflows/instances/'.$instance->id)
            ->assertOk()
            ->assertJsonPath('actions.0.stepOrder', 1)
            ->assertJsonPath('actions.0.action', 'Approved');
    }

    public function test_payroll_generation_uses_tax_rules_and_finalizes_payslip_items(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $admin = $this->user('SuperAdmin');
        $department = Department::query()->create([
            'name' => 'Finance',
            'code' => 'FIN',
            'description' => '',
            'annual_budget' => 0,
        ]);
        $employee = Employee::query()->create([
            'employee_code' => 'EMP-100',
            'first_name' => 'Jordan',
            'last_name' => 'Lee',
            'email' => 'jordan@example.com',
            'job_title' => 'Analyst',
            'department_id' => $department->id,
            'hire_date' => '2024-01-01',
            'salary' => 120000,
            'country' => 'United States',
            'payroll_currency' => 'USD',
            'status' => 'Active',
        ]);
        Sanctum::actingAs($admin);

        $this->getJson('/api/payroll/rules')->assertOk()->assertJsonFragment(['country' => 'United States']);
        $response = $this->postJson('/api/payroll/runs', [
            'year' => 2026,
            'month' => 1,
            'payFrequency' => 'Monthly',
            'submitForApproval' => false,
        ])->assertOk()
            ->assertJsonPath('status', 'Draft')
            ->assertJsonPath('itemCount', 1)
            ->assertJsonPath('totalGrossBaseCurrency', 10000)
            ->assertJsonPath('totalTaxBaseCurrency', 1680);

        $runId = $response->json('id');
        $itemResponse = $this->getJson('/api/payroll/runs/'.$runId.'/items')
            ->assertOk()
            ->assertJsonPath('0.employeeId', $employee->id)
            ->assertJsonPath('0.netSalary', 7555);
        $itemId = $itemResponse->json('0.id');

        $this->patchJson('/api/payroll/runs/'.$runId.'/review', ['status' => 'Approved'])
            ->assertOk()
            ->assertJsonPath('status', 'Approved');
        $this->assertDatabaseHas('payroll_items', ['id' => $itemId, 'is_finalized' => true]);
    }

    public function test_notifications_announcements_and_document_upload_contracts(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $admin = $this->user('SuperAdmin');
        $recipient = $this->user('Employee');
        Sanctum::actingAs($admin);

        $this->postJson('/api/notifications/send?recipientUserId='.$recipient->id.'&title=Notice&message=Welcome')
            ->assertOk()
            ->assertJsonPath('recipientUserId', $recipient->id)
            ->assertJsonPath('isRead', false);
        $this->postJson('/api/notifications/announcements', [
            'title' => 'Office update',
            'content' => 'The office will open at 9 AM.',
            'audience' => 'All',
        ])->assertOk()->assertJsonPath('createdByUserId', $admin->id);

        Storage::fake('local');
        $upload = $this->post('/api/documents/upload', [
            'file' => UploadedFile::fake()->createWithContent('policy.pdf', 'policy contents'),
            'title' => 'Workplace policy',
            'category' => 'Policy',
        ])->assertOk()
            ->assertJsonPath('title', 'Workplace policy')
            ->assertJsonPath('isVerified', false);
        $documentId = $upload->json('id');
        $storedName = $upload->json('storedFileName');
        Storage::disk('local')->assertExists('hr-documents/'.$storedName);
        $this->getJson('/api/documents?category=Policy')->assertOk()->assertJsonPath('0.id', $documentId);
        $this->patchJson('/api/documents/'.$documentId.'/verify?isVerified=true', [])
            ->assertOk()->assertJsonPath('isVerified', true);
        $this->get('/api/documents/'.$documentId.'/download')->assertOk();
    }

    public function test_helpdesk_ticket_messages_assignment_and_status_transitions(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $admin = $this->user('SuperAdmin');
        $department = Department::query()->create([
            'name' => 'Support',
            'code' => 'SUP',
            'description' => '',
            'annual_budget' => 0,
        ]);
        $employee = Employee::query()->create([
            'employee_code' => 'EMP-200',
            'first_name' => 'Taylor',
            'last_name' => 'Reed',
            'email' => 'taylor@example.com',
            'job_title' => 'Support Analyst',
            'department_id' => $department->id,
            'hire_date' => '2024-01-01',
            'salary' => 60000,
            'status' => 'Active',
        ]);
        Sanctum::actingAs($admin);

        $ticketResponse = $this->postJson('/api/helpdesk', [
            'subject' => 'Cannot access payslip',
            'description' => 'The latest payslip page is unavailable.',
            'category' => 'Payroll',
            'priority' => 'High',
        ])->assertCreated()
            ->assertJsonPath('status', 'Open')
            ->assertJsonPath('messageCount', 0);
        $ticketId = $ticketResponse->json('id');

        $this->postJson('/api/helpdesk/'.$ticketId.'/messages', ['message' => 'Please check the account.'])
            ->assertOk()->assertJsonPath('isInternalNote', false);
        $this->postJson('/api/helpdesk/'.$ticketId.'/internal-notes', ['message' => 'Internal investigation started.'])
            ->assertOk()->assertJsonPath('isInternalNote', true);
        $this->postJson('/api/helpdesk/'.$ticketId.'/assign', ['assignedToEmployeeId' => $employee->id])
            ->assertOk()->assertJsonPath('status', 'Assigned');
        $this->patchJson('/api/helpdesk/'.$ticketId.'/status', ['status' => 'InProgress'])
            ->assertOk()->assertJsonPath('status', 'InProgress');
        $this->postJson('/api/helpdesk/'.$ticketId.'/close', ['resolutionSummary' => 'Access restored.'])
            ->assertOk()->assertJsonPath('status', 'Closed');
        $this->postJson('/api/helpdesk/'.$ticketId.'/reopen')
            ->assertOk()->assertJsonPath('status', 'Reopened');
        $this->getJson('/api/helpdesk/'.$ticketId)
            ->assertOk()
            ->assertJsonPath('messages.1.isInternalNote', true)
            ->assertJsonPath('ticket.ticketNumber', 'HD-'.now()->utc()->year.'-0001');
        $this->getJson('/api/helpdesk/summary')
            ->assertOk()
            ->assertJsonPath('totalTickets', 1)
            ->assertJsonPath('openCount', 1);
    }

    public function test_enterprise_performance_recruitment_training_assets_and_expenses(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $admin = $this->user('SuperAdmin');
        $department = Department::query()->create([
            'name' => 'Operations',
            'code' => 'OPS',
            'description' => '',
            'annual_budget' => 0,
        ]);
        $employee = Employee::query()->create([
            'employee_code' => 'EMP-300',
            'first_name' => 'Morgan',
            'last_name' => 'Park',
            'email' => 'morgan@example.com',
            'job_title' => 'Coordinator',
            'department_id' => $department->id,
            'hire_date' => '2024-01-01',
            'salary' => 72000,
            'status' => 'Active',
        ]);
        $employeeUser = $this->user('Employee');
        $employeeUser->update(['employee_id' => $employee->id]);
        Sanctum::actingAs($admin);

        $goal = $this->postJson('/api/performance/goals', [
            'employeeId' => $employee->id,
            'title' => 'Complete onboarding',
            'period' => 'Q1 2026',
        ])->assertOk()->assertJsonPath('progressPercent', 0);
        $this->patchJson('/api/performance/goals/'.$goal->json('id').'/progress?percent=65&status=InProgress', [])
            ->assertOk()->assertJsonPath('progressPercent', 65);
        $this->postJson('/api/performance/reviews', [
            'employeeId' => $employee->id,
            'employeeName' => 'Morgan Park',
            'rating' => 4.5,
        ])->assertOk()->assertJsonPath('reviewedByUserId', $admin->id);

        $job = $this->postJson('/api/recruitment/jobs', [
            'title' => 'HR Generalist',
            'departmentId' => $department->id,
            'description' => 'Support people operations.',
        ])->assertOk()->assertJsonPath('status', 'Open');
        $candidate = $this->postJson('/api/recruitment/candidates', [
            'jobOpeningId' => $job->json('id'),
            'fullName' => 'Alex Candidate',
            'email' => 'alex.candidate@example.com',
        ])->assertOk()->assertJsonPath('stage', 'Applied');
        $this->patchJson('/api/recruitment/candidates/'.$candidate->json('id').'/stage?stage=Interview', [])
            ->assertOk()->assertJsonPath('stage', 'Interview');
        $this->postJson('/api/recruitment/interviews', [
            'candidateId' => $candidate->json('id'),
            'scheduledAtUtc' => '2026-01-10T12:00:00Z',
        ])->assertOk()->assertJsonPath('status', 'Scheduled');

        $program = $this->postJson('/api/training/programs', [
            'title' => 'Workplace safety',
            'startDate' => '2026-01-15',
        ])->assertOk();
        $enrollment = $this->postJson('/api/training/programs/'.$program->json('id').'/enroll?employeeId='.$employee->id.'&employeeName=Morgan%20Park', [])
            ->assertOk()->assertJsonPath('status', 'Enrolled');
        $this->patchJson('/api/training/enrollments/'.$enrollment->json('id').'/progress?percent=100&feedback=Complete', [])
            ->assertOk()->assertJsonPath('status', 'Completed');

        $asset = $this->postJson('/api/assets', [
            'name' => 'Laptop',
            'serialNumber' => 'abc-123',
            'purchaseDate' => '2026-01-01',
            'purchasePrice' => 1500,
        ])->assertOk()->assertJsonPath('serialNumber', 'ABC-123');
        $this->postJson('/api/assets/'.$asset->json('id').'/assign?employeeId='.$employee->id.'&employeeName=Morgan%20Park', [])
            ->assertOk()->assertJsonPath('status', 'Assigned');
        $this->postJson('/api/assets/'.$asset->json('id').'/return')
            ->assertOk()->assertJsonPath('status', 'Available');

        $expense = $this->postJson('/api/expenses', [
            'employeeId' => $employee->id,
            'amount' => 42.5,
            'currency' => 'USD',
            'description' => 'Travel to client site',
        ])->assertOk()->assertJsonPath('status', 'Pending');
        $this->patchJson('/api/expenses/'.$expense->json('id').'/review?status=Approved&comment=Approved', [])
            ->assertOk()->assertJsonPath('status', 'Approved');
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
