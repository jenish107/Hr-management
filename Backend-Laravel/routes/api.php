<?php

use App\Http\Controllers\Api\ApprovalWorkflowsController;
use App\Http\Controllers\Api\AnalyticsController;
use App\Http\Controllers\Api\AttendanceController;
use App\Http\Controllers\Api\AuditLogsController;
use App\Http\Controllers\Api\AuthController;
use App\Http\Controllers\Api\CompanySettingsController;
use App\Http\Controllers\Api\DashboardController;
use App\Http\Controllers\Api\DepartmentsController;
use App\Http\Controllers\Api\DesignationsController;
use App\Http\Controllers\Api\DocumentsController;
use App\Http\Controllers\Api\EmployeesController;
use App\Http\Controllers\Api\EnterpriseController;
use App\Http\Controllers\Api\HelpdeskController;
use App\Http\Controllers\Api\LeaveRequestsController;
use App\Http\Controllers\Api\NotificationsController;
use App\Http\Controllers\Api\OffboardingController;
use App\Http\Controllers\Api\OnboardingController;
use App\Http\Controllers\Api\PayrollController;
use App\Http\Controllers\Api\RolesController;
use App\Http\Controllers\Api\UsersController;
use Illuminate\Support\Facades\Route;

Route::middleware('throttle:15,1')->prefix('auth')->group(function () {
    Route::post('/signup', [AuthController::class, 'signup']);
    Route::post('/login', [AuthController::class, 'login']);
    Route::post('/verify-otp', [AuthController::class, 'verifyOtp']);
    Route::post('/refresh', [AuthController::class, 'refresh']);
    Route::post('/resend-otp', [AuthController::class, 'resendOtp']);
});

Route::middleware(['auth:sanctum', 'active'])->prefix('auth')->group(function () {
    Route::post('/logout', [AuthController::class, 'logout']);
    Route::get('/me', [AuthController::class, 'me']);
});

Route::middleware(['auth:sanctum', 'active', 'role:HR,SuperAdmin'])
    ->apiResource('departments', DepartmentsController::class);

Route::middleware(['auth:sanctum', 'active'])->prefix('designations')->group(function () {
    Route::get('/', [DesignationsController::class, 'index'])->middleware('permission:employee.view');
    Route::get('/{id}', [DesignationsController::class, 'show'])->whereNumber('id')->middleware('permission:employee.view');
    Route::post('/', [DesignationsController::class, 'store'])->middleware('permission:department.manage');
    Route::put('/{id}', [DesignationsController::class, 'update'])->whereNumber('id')->middleware('permission:department.manage');
    Route::delete('/{id}', [DesignationsController::class, 'destroy'])->whereNumber('id')->middleware('permission:department.manage');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('employees')->group(function () {
    Route::get('/', [EmployeesController::class, 'index'])->middleware('permission:employee.view');
    Route::get('/export', [EmployeesController::class, 'export'])->middleware('permission:employee.view');
    Route::get('/{id}/history', [EmployeesController::class, 'history'])->whereNumber('id')->middleware('permission:employee.view');
    Route::get('/{id}', [EmployeesController::class, 'show'])->whereNumber('id')->middleware('permission:employee.view');
    Route::post('/', [EmployeesController::class, 'store'])->middleware('permission:employee.create');
    Route::post('/{id}/lifecycle', [EmployeesController::class, 'lifecycle'])->whereNumber('id')->middleware('permission:employee.update');
    Route::put('/{id}', [EmployeesController::class, 'update'])->whereNumber('id')->middleware('permission:employee.update');
    Route::delete('/{id}', [EmployeesController::class, 'destroy'])->whereNumber('id')->middleware('permission:employee.archive');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('leaves')->group(function () {
    Route::get('/', [LeaveRequestsController::class, 'index'])->middleware('permission:leave.view');
    Route::post('/', [LeaveRequestsController::class, 'store'])->middleware('permission:leave.apply');
    Route::post('/apply', [LeaveRequestsController::class, 'apply'])->middleware('permission:leave.apply');
    Route::post('/{id}/cancel', [LeaveRequestsController::class, 'cancel'])->whereNumber('id')->middleware('permission:leave.apply');
    Route::patch('/{id}/review', [LeaveRequestsController::class, 'review'])->whereNumber('id')->middleware('permission:leave.approve');
    Route::get('/types', [LeaveRequestsController::class, 'types'])->middleware('permission:leave.view');
    Route::post('/types', [LeaveRequestsController::class, 'createType'])->middleware('permission:settings.manage');
    Route::get('/balances', [LeaveRequestsController::class, 'balances'])->middleware('permission:leave.view');
    Route::get('/holidays', [LeaveRequestsController::class, 'holidays'])->middleware('permission:leave.view');
    Route::post('/holidays', [LeaveRequestsController::class, 'createHoliday'])->middleware('permission:settings.manage');
    Route::delete('/holidays/{id}', [LeaveRequestsController::class, 'deleteHoliday'])->whereNumber('id')->middleware('permission:settings.manage');
});

Route::middleware(['auth:sanctum', 'active'])->get('/dashboard', [DashboardController::class, 'summary']);
Route::middleware(['auth:sanctum', 'active', 'permission:employee.view_all'])
    ->get('/analytics/overview', [AnalyticsController::class, 'overview']);

Route::middleware(['auth:sanctum', 'active'])->prefix('settings/company')->group(function () {
    Route::get('/public', [CompanySettingsController::class, 'publicProfile']);
    Route::get('/', [CompanySettingsController::class, 'show'])->middleware('permission:settings.view');
    Route::put('/', [CompanySettingsController::class, 'update'])->middleware('permission:settings.manage');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('roles')->group(function () {
    Route::get('/', [RolesController::class, 'index'])->middleware('permission:role.view');
    Route::get('/permissions', [RolesController::class, 'permissions'])->middleware('permission:role.view');
    Route::put('/{id}/permissions', [RolesController::class, 'updatePermissions'])->whereNumber('id')->middleware('permission:role.manage');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('users')->group(function () {
    Route::get('/', [UsersController::class, 'index'])->middleware('permission:user.manage');
    Route::patch('/{id}/role', [UsersController::class, 'updateRole'])->whereNumber('id')->middleware('permission:user.manage');
    Route::patch('/{id}/status', [UsersController::class, 'updateStatus'])->whereNumber('id')->middleware('permission:user.manage');
});

Route::middleware(['auth:sanctum', 'active', 'permission:audit.view'])->get('/audit-logs', [AuditLogsController::class, 'index']);

Route::middleware(['auth:sanctum', 'active'])->prefix('workflows')->group(function () {
    Route::get('/', [ApprovalWorkflowsController::class, 'index'])->middleware('permission:settings.view');
    Route::post('/', [ApprovalWorkflowsController::class, 'store'])->middleware('permission:settings.manage');
    Route::patch('/{id}/active', [ApprovalWorkflowsController::class, 'setActive'])->whereNumber('id')->middleware('permission:settings.manage');
    Route::get('/instances/{id}', [ApprovalWorkflowsController::class, 'showInstance'])->whereNumber('id');
    Route::post('/instances/{id}/action', [ApprovalWorkflowsController::class, 'performAction'])->whereNumber('id');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('payroll')->group(function () {
    Route::get('/rules', [PayrollController::class, 'rules'])->middleware('permission:payroll.view');
    Route::post('/rules', [PayrollController::class, 'createRule'])->middleware('permission:payroll.manage');
    Route::get('/exchange-rates', [PayrollController::class, 'exchangeRates'])->middleware('permission:payroll.view');
    Route::post('/exchange-rates', [PayrollController::class, 'createExchangeRate'])->middleware('permission:payroll.manage');
    Route::get('/salary-structures', [PayrollController::class, 'salaryStructures'])->middleware('permission:payroll.view');
    Route::post('/salary-structures', [PayrollController::class, 'upsertSalaryStructure'])->middleware('permission:payroll.manage');
    Route::get('/runs', [PayrollController::class, 'runs'])->middleware('permission:payroll.view');
    Route::get('/runs/{id}/items', [PayrollController::class, 'runItems'])->whereNumber('id')->middleware('permission:payroll.view');
    Route::post('/runs', [PayrollController::class, 'generateRun'])->middleware('permission:payroll.manage');
    Route::patch('/runs/{id}/review', [PayrollController::class, 'reviewRun'])->whereNumber('id')->middleware('permission:payroll.approve');
    Route::get('/my-payslips', [PayrollController::class, 'myPayslips']);
    Route::get('/items/{id}/payslip', [PayrollController::class, 'payslip'])->whereNumber('id');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('notifications')->group(function () {
    Route::get('/overview', [NotificationsController::class, 'overview']);
    Route::get('/', [NotificationsController::class, 'index']);
    Route::get('/unread-count', [NotificationsController::class, 'unreadCount']);
    Route::patch('/{id}/read', [NotificationsController::class, 'markRead'])->whereNumber('id');
    Route::patch('/read-all', [NotificationsController::class, 'markAllRead']);
    Route::post('/read-all', [NotificationsController::class, 'markAllRead']);
    Route::delete('/{id}', [NotificationsController::class, 'destroy'])->whereNumber('id');
    Route::get('/stream', [NotificationsController::class, 'stream']);
    Route::post('/send', [NotificationsController::class, 'send'])->middleware('permission:settings.manage');
    Route::get('/announcements', [NotificationsController::class, 'announcements']);
    Route::post('/announcements', [NotificationsController::class, 'createAnnouncement'])->middleware('permission:settings.manage');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('documents')->group(function () {
    Route::get('/', [DocumentsController::class, 'index']);
    Route::post('/upload', [DocumentsController::class, 'upload']);
    Route::get('/{id}/download', [DocumentsController::class, 'download'])->whereNumber('id');
    Route::patch('/{id}/verify', [DocumentsController::class, 'verify'])->whereNumber('id')->middleware('permission:document.manage');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('helpdesk')->group(function () {
    Route::get('/overview', [HelpdeskController::class, 'overview'])->middleware('permission:helpdesk.view');
    Route::get('/summary', [HelpdeskController::class, 'summary'])->middleware('permission:helpdesk.view');
    Route::get('/', [HelpdeskController::class, 'index'])->middleware('permission:helpdesk.view');
    Route::get('/{id}', [HelpdeskController::class, 'show'])->whereNumber('id')->middleware('permission:helpdesk.view');
    Route::post('/', [HelpdeskController::class, 'store'])->middleware('permission:helpdesk.create');
    Route::put('/{id}', [HelpdeskController::class, 'update'])->whereNumber('id')->middleware('permission:helpdesk.view');
    Route::post('/{id}/assign', [HelpdeskController::class, 'assign'])->whereNumber('id')->middleware('permission:helpdesk.assign');
    Route::post('/{id}/messages', [HelpdeskController::class, 'addMessage'])->whereNumber('id')->middleware('permission:helpdesk.view');
    Route::post('/{id}/internal-notes', [HelpdeskController::class, 'addInternalNote'])->whereNumber('id')->middleware('permission:helpdesk.internal_note');
    Route::patch('/{id}/status', [HelpdeskController::class, 'updateStatus'])->whereNumber('id')->middleware('permission:helpdesk.manage');
    Route::post('/{id}/attachments', [HelpdeskController::class, 'linkAttachment'])->whereNumber('id')->middleware('permission:helpdesk.view');
    Route::post('/{id}/close', [HelpdeskController::class, 'close'])->whereNumber('id')->middleware('permission:helpdesk.manage');
    Route::post('/{id}/reopen', [HelpdeskController::class, 'reopen'])->whereNumber('id')->middleware('permission:helpdesk.view');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('performance')->group(function () {
    Route::get('/overview', [EnterpriseController::class, 'performanceOverview'])->middleware('permission:performance.view');
    Route::get('/goals', [EnterpriseController::class, 'goals'])->middleware('permission:performance.view');
    Route::post('/goals', [EnterpriseController::class, 'createGoal'])->middleware('permission:performance.view');
    Route::patch('/goals/{id}/progress', [EnterpriseController::class, 'updateGoalProgress'])->whereNumber('id')->middleware('permission:performance.view');
    Route::get('/reviews', [EnterpriseController::class, 'reviews'])->middleware('permission:performance.view');
    Route::post('/reviews', [EnterpriseController::class, 'createReview'])->middleware('permission:performance.manage');
});

Route::middleware(['auth:sanctum', 'active', 'permission:recruitment.manage'])->prefix('recruitment')->group(function () {
    Route::get('/overview', [EnterpriseController::class, 'recruitmentOverview']);
    Route::get('/jobs', [EnterpriseController::class, 'jobs']);
    Route::post('/jobs', [EnterpriseController::class, 'createJob']);
    Route::get('/candidates', [EnterpriseController::class, 'candidates']);
    Route::post('/candidates', [EnterpriseController::class, 'createCandidate']);
    Route::patch('/candidates/{id}/stage', [EnterpriseController::class, 'updateCandidateStage'])->whereNumber('id');
    Route::get('/interviews', [EnterpriseController::class, 'interviews']);
    Route::post('/interviews', [EnterpriseController::class, 'scheduleInterview']);
});

Route::middleware(['auth:sanctum', 'active'])->prefix('training')->group(function () {
    Route::get('/programs', [EnterpriseController::class, 'trainingPrograms']);
    Route::post('/programs', [EnterpriseController::class, 'createTrainingProgram'])->middleware('permission:training.manage');
    Route::get('/enrollments', [EnterpriseController::class, 'enrollments']);
    Route::post('/programs/{programId}/enroll', [EnterpriseController::class, 'enroll'])->whereNumber('programId');
    Route::patch('/enrollments/{id}/progress', [EnterpriseController::class, 'updateEnrollmentProgress'])->whereNumber('id');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('assets')->group(function () {
    Route::get('/', [EnterpriseController::class, 'assets']);
    Route::post('/', [EnterpriseController::class, 'createAsset'])->middleware('permission:asset.manage');
    Route::post('/{id}/assign', [EnterpriseController::class, 'assignAsset'])->whereNumber('id')->middleware('permission:asset.manage');
    Route::post('/{id}/return', [EnterpriseController::class, 'returnAsset'])->whereNumber('id')->middleware('permission:asset.manage');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('expenses')->group(function () {
    Route::get('/', [EnterpriseController::class, 'expenses']);
    Route::post('/', [EnterpriseController::class, 'submitExpense']);
    Route::patch('/{id}/review', [EnterpriseController::class, 'reviewExpense'])->whereNumber('id')->middleware('permission:expense.approve');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('onboarding')->group(function () {
    Route::get('/overview', [OnboardingController::class, 'overview'])->middleware('permission:onboarding.view');
    Route::get('/summary', [OnboardingController::class, 'summary'])->middleware('permission:onboarding.view');
    Route::get('/', [OnboardingController::class, 'index'])->middleware('permission:onboarding.view');
    Route::get('/{id}', [OnboardingController::class, 'show'])->whereNumber('id')->middleware('permission:onboarding.view');
    Route::post('/', [OnboardingController::class, 'store'])->middleware('permission:onboarding.manage');
    Route::put('/{id}', [OnboardingController::class, 'update'])->whereNumber('id')->middleware('permission:onboarding.manage');
    Route::post('/{id}/submit-approval', [OnboardingController::class, 'submitApproval'])->whereNumber('id')->middleware('permission:onboarding.manage');
    Route::post('/{id}/review', [OnboardingController::class, 'review'])->whereNumber('id')->middleware('permission:onboarding.manage');
    Route::post('/{id}/tasks', [OnboardingController::class, 'addTask'])->whereNumber('id')->middleware('permission:onboarding.manage');
    Route::patch('/{id}/tasks/{taskId}', [OnboardingController::class, 'updateTaskStatus'])->whereNumber('id')->middleware('permission:onboarding.view');
    Route::delete('/{id}/tasks/{taskId}', [OnboardingController::class, 'deleteTask'])->whereNumber('id')->middleware('permission:onboarding.manage');
    Route::post('/{id}/documents/{documentId}', [OnboardingController::class, 'linkDocument'])->whereNumber('id')->whereNumber('documentId')->middleware('permission:onboarding.manage');
    Route::post('/{id}/complete-and-create-employee', [OnboardingController::class, 'completeAndCreateEmployee'])->whereNumber('id')->middleware('permission:onboarding.manage');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('offboarding')->group(function () {
    Route::get('/overview', [OffboardingController::class, 'overview'])->middleware('permission:offboarding.view');
    Route::get('/summary', [OffboardingController::class, 'summary'])->middleware('permission:offboarding.view');
    Route::get('/', [OffboardingController::class, 'index'])->middleware('permission:offboarding.view');
    Route::get('/{id}', [OffboardingController::class, 'show'])->whereNumber('id')->middleware('permission:offboarding.view');
    Route::post('/', [OffboardingController::class, 'store'])->middleware('permission:offboarding.view');
    Route::put('/{id}', [OffboardingController::class, 'update'])->whereNumber('id')->middleware('permission:offboarding.manage');
    Route::post('/{id}/submit-approval', [OffboardingController::class, 'submitApproval'])->whereNumber('id')->middleware('permission:offboarding.view');
    Route::post('/{id}/review', [OffboardingController::class, 'review'])->whereNumber('id')->middleware('permission:offboarding.approve');
    Route::post('/{id}/tasks', [OffboardingController::class, 'addTask'])->whereNumber('id')->middleware('permission:offboarding.manage');
    Route::patch('/{id}/tasks/{taskId}', [OffboardingController::class, 'updateTaskStatus'])->whereNumber('id')->middleware('permission:offboarding.view');
    Route::post('/{id}/exit-interview', [OffboardingController::class, 'saveExitInterview'])->whereNumber('id')->middleware('permission:offboarding.view');
    Route::post('/{id}/complete', [OffboardingController::class, 'complete'])->whereNumber('id')->middleware('permission:offboarding.manage');
});

Route::middleware(['auth:sanctum', 'active'])->prefix('attendance')->group(function () {
    Route::get('/', [AttendanceController::class, 'index'])->middleware('permission:attendance.view');
    Route::get('/export', [AttendanceController::class, 'export'])->middleware('permission:attendance.view');
    Route::post('/check-in', [AttendanceController::class, 'checkIn'])->middleware('permission:attendance.view');
    Route::post('/check-out', [AttendanceController::class, 'checkOut'])->middleware('permission:attendance.view');
    Route::post('/breaks/start', [AttendanceController::class, 'startBreak'])->middleware('permission:attendance.view');
    Route::post('/breaks/end', [AttendanceController::class, 'endBreak'])->middleware('permission:attendance.view');
    Route::post('/self', [AttendanceController::class, 'recordSelf']);
    Route::post('/', [AttendanceController::class, 'store'])->middleware('permission:attendance.manage');
    Route::delete('/{id}', [AttendanceController::class, 'destroy'])->whereNumber('id')->middleware('permission:attendance.manage');
    Route::get('/offices', [AttendanceController::class, 'offices'])->middleware('permission:attendance.view');
    Route::post('/offices', [AttendanceController::class, 'createOffice'])->middleware('permission:attendance.manage');
    Route::put('/offices/{id}', [AttendanceController::class, 'updateOffice'])->whereNumber('id')->middleware('permission:attendance.manage');
    Route::delete('/offices/{id}', [AttendanceController::class, 'deleteOffice'])->whereNumber('id')->middleware('permission:attendance.manage');
    Route::get('/shifts', [AttendanceController::class, 'shifts'])->middleware('permission:attendance.view');
    Route::post('/shifts', [AttendanceController::class, 'createShift'])->middleware('permission:attendance.manage');
    Route::put('/shifts/{id}', [AttendanceController::class, 'updateShift'])->whereNumber('id')->middleware('permission:attendance.manage');
    Route::delete('/shifts/{id}', [AttendanceController::class, 'deleteShift'])->whereNumber('id')->middleware('permission:attendance.manage');
    Route::get('/corrections', [AttendanceController::class, 'corrections'])->middleware('permission:attendance.view');
    Route::post('/corrections', [AttendanceController::class, 'createCorrection'])->middleware('permission:attendance.view');
    Route::patch('/corrections/{id}/review', [AttendanceController::class, 'reviewCorrection'])->whereNumber('id')->middleware('permission:attendance.approve');
});
