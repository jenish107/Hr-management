<?php

namespace Database\Seeders;

use App\Models\Permission;
use App\Models\Role;
use App\Models\ApprovalWorkflow;
use App\Models\HolidayRecord;
use App\Models\ExchangeRate;
use App\Models\LeaveTypeDefinition;
use App\Models\PayrollRule;
use Illuminate\Database\Seeder;
use Illuminate\Support\Facades\DB;

class HrDefaultsSeeder extends Seeder
{
    public function run(): void
    {
        $catalog = [
            ['employee.view', 'Employees', 'View own or scoped employee profiles'],
            ['employee.view_all', 'Employees', 'View all company employee records'],
            ['employee.create', 'Employees', 'Create new employee records'],
            ['employee.update', 'Employees', 'Update employee records'],
            ['employee.archive', 'Employees', 'Archive/deactivate employee records'],
            ['employee.salary.view', 'Employees', 'View sensitive employee salary figures'],
            ['department.view', 'Departments', 'View departments'],
            ['department.manage', 'Departments', 'Create, update, and delete departments'],
            ['attendance.view', 'Attendance', 'View own or scoped attendance records'],
            ['attendance.view_all', 'Attendance', 'View all company attendance records'],
            ['attendance.manage', 'Attendance', 'Record, modify, or delete attendance entries'],
            ['attendance.approve', 'Attendance', 'Approve attendance correction requests'],
            ['leave.apply', 'Leaves', 'Submit leave requests'],
            ['leave.view', 'Leaves', 'View own or scoped leave requests'],
            ['leave.view_all', 'Leaves', 'View all company leave requests'],
            ['leave.approve', 'Leaves', 'Approve or reject leave requests'],
            ['payroll.view', 'Payroll', 'View payroll information'],
            ['payroll.manage', 'Payroll', 'Create and calculate payroll runs'],
            ['payroll.approve', 'Payroll', 'Approve payroll runs'],
            ['performance.view', 'Performance', 'View performance reviews and goals'],
            ['performance.manage', 'Performance', 'Manage performance reviews and cycles'],
            ['recruitment.manage', 'Recruitment', 'Manage job openings and candidates'],
            ['training.manage', 'Training', 'Manage training programs and enrollments'],
            ['asset.manage', 'Assets', 'Manage company assets and assignments'],
            ['expense.approve', 'Expenses', 'Approve expense claims'],
            ['document.manage', 'Documents', 'Manage and verify company/employee documents'],
            ['onboarding.view', 'Onboarding', 'View assigned or scoped employee onboarding records'],
            ['onboarding.manage', 'Onboarding', 'Create, approve, and manage employee onboarding workflows'],
            ['offboarding.view', 'Offboarding', 'View own or scoped employee offboarding records'],
            ['offboarding.manage', 'Offboarding', 'Create, manage, and finalize employee offboarding records'],
            ['offboarding.approve', 'Offboarding', 'Approve or reject employee resignation requests'],
            ['offboarding.clearance', 'Offboarding', 'Complete IT, Finance, HR, and Document clearance tasks'],
            ['helpdesk.view', 'Helpdesk', 'View own or assigned HR support tickets'],
            ['helpdesk.create', 'Helpdesk', 'Create HR support tickets'],
            ['helpdesk.manage', 'Helpdesk', 'View, update, resolve, and close HR support tickets'],
            ['helpdesk.assign', 'Helpdesk', 'Assign HR support tickets to HR staff'],
            ['helpdesk.internal_note', 'Helpdesk', 'View and add private HR internal notes on tickets'],
            ['settings.view', 'Settings', 'View full company settings'],
            ['settings.manage', 'Settings', 'Update global company settings'],
            ['audit.view', 'Audit', 'View security and compliance audit logs'],
            ['role.view', 'RBAC', 'View roles and permission matrices'],
            ['role.manage', 'RBAC', 'Modify role permissions'],
            ['user.manage', 'RBAC', 'Manage user accounts, roles, and activation status'],
        ];

        foreach ($catalog as [$key, $module, $description]) {
            Permission::query()->updateOrCreate(
                ['key' => $key],
                ['module' => $module, 'description' => $description],
            );
        }

        $allKeys = array_column($catalog, 0);
        $employee = ['employee.view', 'attendance.view', 'leave.apply', 'leave.view', 'performance.view', 'onboarding.view', 'offboarding.view', 'helpdesk.view', 'helpdesk.create'];
        $roleDefinitions = [
            ['SuperAdmin', 'Super Admin', 'Full platform-level administrative access.', 100, $allKeys],
            ['HR', 'Admin / HR', 'Company-level HR, people operations, settings, and payroll management.', 80, [
                'employee.view', 'employee.view_all', 'employee.create', 'employee.update', 'employee.archive', 'employee.salary.view',
                'department.view', 'department.manage',
                'attendance.view', 'attendance.view_all', 'attendance.manage', 'attendance.approve',
                'leave.apply', 'leave.view', 'leave.view_all', 'leave.approve',
                'payroll.view', 'payroll.manage', 'payroll.approve',
                'performance.view', 'performance.manage', 'recruitment.manage', 'training.manage', 'asset.manage',
                'expense.approve', 'document.manage', 'settings.view', 'settings.manage', 'audit.view', 'role.view', 'user.manage',
                'onboarding.view', 'onboarding.manage', 'offboarding.view', 'offboarding.manage', 'offboarding.approve', 'offboarding.clearance',
                'helpdesk.view', 'helpdesk.create', 'helpdesk.manage', 'helpdesk.assign', 'helpdesk.internal_note',
            ]],
            ['Manager', 'Manager', 'Department-level manager with team oversight and approval authority.', 60, [
                'employee.view', 'department.view', 'attendance.view', 'attendance.approve', 'leave.apply', 'leave.view', 'leave.approve',
                'performance.view', 'performance.manage', 'expense.approve', 'settings.view', 'onboarding.view', 'offboarding.view',
                'offboarding.approve', 'helpdesk.view', 'helpdesk.create',
            ]],
            ['TeamLeader', 'Team Leader', 'Team lead with scoped team visibility and first-level approval rights.', 40, [
                'employee.view', 'attendance.view', 'attendance.approve', 'leave.apply', 'leave.view', 'leave.approve',
                'performance.view', 'onboarding.view', 'offboarding.view', 'helpdesk.view', 'helpdesk.create',
            ]],
            ['Employee', 'Employee', 'Standard employee self-service access to personal records.', 10, $employee],
        ];

        foreach ($roleDefinitions as [$code, $name, $description, $level, $permissionKeys]) {
            $role = Role::query()->firstOrCreate(
                ['code' => $code],
                [
                    'name' => $name,
                    'description' => $description,
                    'hierarchy_level' => $level,
                    'is_system' => true,
                ],
            );

            if ($role->wasRecentlyCreated) {
                $role->permissions()->sync(Permission::query()->whereIn('key', $permissionKeys)->pluck('id'));
            } elseif ($code !== 'SuperAdmin') {
                $role->permissions()->syncWithoutDetaching(
                    Permission::query()->whereIn('key', array_intersect($permissionKeys, [
                        'onboarding.view', 'onboarding.manage', 'offboarding.view', 'offboarding.manage',
                        'offboarding.approve', 'offboarding.clearance', 'helpdesk.view', 'helpdesk.create',
                        'helpdesk.manage', 'helpdesk.assign', 'helpdesk.internal_note',
                    ]))->pluck('id'),
                );
            }
        }

        foreach ([
            [
                'module' => 'Leave',
                'name' => 'Standard Leave Approval',
                'description' => 'Default multi-level leave approval: Team Leader -> Manager -> Admin / HR.',
                'steps' => [
                    ['name' => 'Team Leader Review', 'approverRole' => 'TeamLeader'],
                    ['name' => 'Manager Review', 'approverRole' => 'Manager'],
                    ['name' => 'HR Final Approval', 'approverRole' => 'HR'],
                ],
            ],
            [
                'module' => 'Onboarding',
                'name' => 'Standard Onboarding Approval',
                'description' => 'Default HR approval workflow for new hire onboarding records.',
                'steps' => [['name' => 'HR Approval', 'approverRole' => 'HR']],
            ],
            [
                'module' => 'Offboarding',
                'name' => 'Standard Offboarding Approval',
                'description' => 'Default resignation approval: Manager Review → HR Final Approval.',
                'steps' => [
                    ['name' => 'Manager Review', 'approverRole' => 'Manager'],
                    ['name' => 'HR Final Approval', 'approverRole' => 'HR'],
                ],
            ],
        ] as $definition) {
            $workflow = ApprovalWorkflow::query()->firstOrCreate(
                ['module' => $definition['module'], 'department_id' => null],
                [
                    'name' => $definition['name'],
                    'description' => $definition['description'],
                    'is_active' => true,
                ],
            );
            foreach ($definition['steps'] as $index => $step) {
                $workflow->steps()->firstOrCreate(
                    ['step_order' => $index + 1],
                    [
                        'name' => $step['name'],
                        'approver_type' => 'Role',
                        'approver_role' => $step['approverRole'],
                        'is_parallel' => false,
                        'is_required' => true,
                    ],
                );
            }
        }

        foreach ([
            [
                'country' => 'United States', 'currency' => 'USD',
                'tax_brackets' => [
                    ['minAmount' => 0, 'maxAmount' => 3000, 'ratePercent' => 10],
                    ['minAmount' => 3000, 'maxAmount' => 8000, 'ratePercent' => 18],
                    ['minAmount' => 8000, 'maxAmount' => null, 'ratePercent' => 24],
                ],
                'employee_contribution_percent' => 7.65, 'employer_contribution_percent' => 7.65,
                'overtime_multiplier' => 1.5,
            ],
            [
                'country' => 'India', 'currency' => 'INR',
                'tax_brackets' => [
                    ['minAmount' => 0, 'maxAmount' => 60000, 'ratePercent' => 0],
                    ['minAmount' => 60000, 'maxAmount' => 120000, 'ratePercent' => 10],
                    ['minAmount' => 120000, 'maxAmount' => null, 'ratePercent' => 20],
                ],
                'employee_contribution_percent' => 12, 'employer_contribution_percent' => 12,
                'overtime_multiplier' => 2,
            ],
            [
                'country' => 'United Kingdom', 'currency' => 'GBP',
                'tax_brackets' => [
                    ['minAmount' => 0, 'maxAmount' => 1048, 'ratePercent' => 0],
                    ['minAmount' => 1048, 'maxAmount' => 4189, 'ratePercent' => 20],
                    ['minAmount' => 4189, 'maxAmount' => null, 'ratePercent' => 40],
                ],
                'employee_contribution_percent' => 8, 'employer_contribution_percent' => 13.8,
                'overtime_multiplier' => 1.5,
            ],
        ] as $rule) {
            PayrollRule::query()->firstOrCreate(
                ['country' => $rule['country'], 'effective_date' => '2026-01-01'],
                array_merge($rule, [
                    'effective_date' => '2026-01-01',
                    'pay_frequency' => 'Monthly',
                    'standard_working_days_per_month' => 22,
                    'standard_hours_per_day' => 8,
                    'is_active' => true,
                ]),
            );
        }
        foreach ([
            ['INR', 'USD', 0.012],
            ['GBP', 'USD', 1.27],
            ['EUR', 'USD', 1.09],
        ] as [$fromCurrency, $toCurrency, $rate]) {
            ExchangeRate::query()->firstOrCreate(
                ['from_currency' => $fromCurrency, 'to_currency' => $toCurrency, 'effective_date' => '2026-01-01'],
                ['rate' => $rate, 'source' => 'DefaultSeed'],
            );
        }

        DB::table('company_settings')->insertOrIgnore([
            'id' => 1,
            'company_name' => 'PeoplePulse HR',
            'country' => 'United States',
            'default_timezone' => 'UTC',
            'default_currency' => 'USD',
            'working_days' => json_encode(['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'], JSON_THROW_ON_ERROR),
            'attendance' => json_encode([
                'allowWebAttendance' => true,
                'allowGpsAttendance' => true,
                'requireGpsForOfficeStaff' => false,
                'defaultGeofenceRadiusMeters' => 150,
                'workStartTime' => '09:00',
                'workEndTime' => '17:30',
                'gracePeriodMinutes' => 15,
                'halfDayHoursThreshold' => 4,
            ], JSON_THROW_ON_ERROR),
            'payroll' => json_encode([
                'defaultPayFrequency' => 'Monthly',
                'payDayOfMonth' => 28,
                'overtimeMultiplier' => 1.5,
                'taxYearStartMonth' => 1,
            ], JSON_THROW_ON_ERROR),
            'created_at' => now(),
            'updated_at' => now(),
        ]);

        foreach ([
            ['Annual Leave', 'ANNUAL', 20, true, true],
            ['Sick Leave', 'SICK', 10, true, true],
            ['Personal Leave', 'PERSONAL', 5, true, true],
            ['Parental Leave', 'PARENTAL', 60, true, false],
            ['Unpaid Leave', 'UNPAID', 365, false, true],
        ] as [$name, $code, $quota, $paid, $halfDay]) {
            LeaveTypeDefinition::query()->firstOrCreate(
                ['code' => $code],
                [
                    'name' => $name,
                    'annual_quota_days' => $quota,
                    'is_paid' => $paid,
                    'allow_half_day' => $halfDay,
                    'requires_document' => false,
                    'is_active' => true,
                ],
            );
        }

        $year = now()->utc()->year;
        foreach ([
            ["New Year's Day", "{$year}-01-01"],
            ['Independence Day', "{$year}-07-04"],
            ['Christmas Day', "{$year}-12-25"],
        ] as [$name, $date]) {
            HolidayRecord::query()->firstOrCreate(
                ['name' => $name, 'date' => $date],
                ['country' => 'United States', 'is_optional' => false, 'description' => ''],
            );
        }
    }
}
