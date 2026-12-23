using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace HrManagement.Backend.Models;

public static class PermissionKeys
{
    public const string EmployeeView = "employee.view";
    public const string EmployeeViewAll = "employee.view_all";
    public const string EmployeeCreate = "employee.create";
    public const string EmployeeUpdate = "employee.update";
    public const string EmployeeArchive = "employee.archive";
    public const string EmployeeSalaryView = "employee.salary.view";

    public const string DepartmentView = "department.view";
    public const string DepartmentManage = "department.manage";

    public const string AttendanceView = "attendance.view";
    public const string AttendanceViewAll = "attendance.view_all";
    public const string AttendanceManage = "attendance.manage";
    public const string AttendanceApprove = "attendance.approve";

    public const string LeaveApply = "leave.apply";
    public const string LeaveView = "leave.view";
    public const string LeaveViewAll = "leave.view_all";
    public const string LeaveApprove = "leave.approve";

    public const string PayrollView = "payroll.view";
    public const string PayrollManage = "payroll.manage";
    public const string PayrollApprove = "payroll.approve";

    public const string PerformanceView = "performance.view";
    public const string PerformanceManage = "performance.manage";

    public const string RecruitmentManage = "recruitment.manage";
    public const string TrainingManage = "training.manage";
    public const string AssetManage = "asset.manage";
    public const string ExpenseApprove = "expense.approve";
    public const string DocumentManage = "document.manage";

    public const string OnboardingView = "onboarding.view";
    public const string OnboardingManage = "onboarding.manage";

    public const string OffboardingView = "offboarding.view";
    public const string OffboardingManage = "offboarding.manage";
    public const string OffboardingApprove = "offboarding.approve";
    public const string OffboardingClearance = "offboarding.clearance";

    public const string HelpdeskView = "helpdesk.view";
    public const string HelpdeskCreate = "helpdesk.create";
    public const string HelpdeskManage = "helpdesk.manage";
    public const string HelpdeskAssign = "helpdesk.assign";
    public const string HelpdeskInternalNote = "helpdesk.internal_note";

    public const string SettingsView = "settings.view";
    public const string SettingsManage = "settings.manage";
    public const string AuditView = "audit.view";
    public const string RoleView = "role.view";
    public const string RoleManage = "role.manage";
    public const string UserManage = "user.manage";

    public static readonly (string Key, string Module, string Description)[] All =
    [
        (EmployeeView, "Employees", "View own or scoped employee profiles"),
        (EmployeeViewAll, "Employees", "View all company employee records"),
        (EmployeeCreate, "Employees", "Create new employee records"),
        (EmployeeUpdate, "Employees", "Update employee records"),
        (EmployeeArchive, "Employees", "Archive/deactivate employee records"),
        (EmployeeSalaryView, "Employees", "View sensitive employee salary figures"),
        (DepartmentView, "Departments", "View departments"),
        (DepartmentManage, "Departments", "Create, update, and delete departments"),
        (AttendanceView, "Attendance", "View own or scoped attendance records"),
        (AttendanceViewAll, "Attendance", "View all company attendance records"),
        (AttendanceManage, "Attendance", "Record, modify, or delete attendance entries"),
        (AttendanceApprove, "Attendance", "Approve attendance correction requests"),
        (LeaveApply, "Leaves", "Submit leave requests"),
        (LeaveView, "Leaves", "View own or scoped leave requests"),
        (LeaveViewAll, "Leaves", "View all company leave requests"),
        (LeaveApprove, "Leaves", "Approve or reject leave requests"),
        (PayrollView, "Payroll", "View payroll information"),
        (PayrollManage, "Payroll", "Create and calculate payroll runs"),
        (PayrollApprove, "Payroll", "Approve payroll runs"),
        (PerformanceView, "Performance", "View performance reviews and goals"),
        (PerformanceManage, "Performance", "Manage performance reviews and cycles"),
        (RecruitmentManage, "Recruitment", "Manage job openings and candidates"),
        (TrainingManage, "Training", "Manage training programs and enrollments"),
        (AssetManage, "Assets", "Manage company assets and assignments"),
        (ExpenseApprove, "Expenses", "Approve expense claims"),
        (DocumentManage, "Documents", "Manage and verify company/employee documents"),
        (OnboardingView, "Onboarding", "View assigned or scoped employee onboarding records"),
        (OnboardingManage, "Onboarding", "Create, approve, and manage employee onboarding workflows"),
        (OffboardingView, "Offboarding", "View own or scoped employee offboarding records"),
        (OffboardingManage, "Offboarding", "Create, manage, and finalize employee offboarding records"),
        (OffboardingApprove, "Offboarding", "Approve or reject employee resignation requests"),
        (OffboardingClearance, "Offboarding", "Complete IT, Finance, HR, and Document clearance tasks"),
        (HelpdeskView, "Helpdesk", "View own or assigned HR support tickets"),
        (HelpdeskCreate, "Helpdesk", "Create HR support tickets"),
        (HelpdeskManage, "Helpdesk", "View, update, resolve, and close HR support tickets"),
        (HelpdeskAssign, "Helpdesk", "Assign HR support tickets to HR staff"),
        (HelpdeskInternalNote, "Helpdesk", "View and add private HR internal notes on tickets"),
        (SettingsView, "Settings", "View full company settings"),
        (SettingsManage, "Settings", "Update global company settings"),
        (AuditView, "Audit", "View security and compliance audit logs"),
        (RoleView, "RBAC", "View roles and permission matrices"),
        (RoleManage, "RBAC", "Modify role permissions"),
        (UserManage, "RBAC", "Manage user accounts, roles, and activation status")
    ];
}

[BsonIgnoreExtraElements]
public class RoleDefinition
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(40)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;

    [StringLength(240)]
    public string Description { get; set; } = string.Empty;

    public int HierarchyLevel { get; set; }

    public bool IsSystem { get; set; } = true;

    public List<string> Permissions { get; set; } = [];
}

[BsonIgnoreExtraElements]
public class PermissionDefinition
{
    [BsonId]
    public int Id { get; set; }

    [Required, StringLength(80)]
    public string Key { get; set; } = string.Empty;

    [Required, StringLength(60)]
    public string Module { get; set; } = string.Empty;

    [StringLength(200)]
    public string Description { get; set; } = string.Empty;
}

public class UpdateRolePermissionsRequest
{
    [Required]
    public List<string> Permissions { get; set; } = [];
}

public class UpdateUserRoleRequest
{
    [Required]
    public UserRole Role { get; set; }

    public int? EmployeeId { get; set; }

    public int? DepartmentId { get; set; }

    [StringLength(200)]
    public string? Reason { get; set; }
}

public class UpdateUserStatusRequest
{
    public bool IsActive { get; set; }

    [StringLength(200)]
    public string? Reason { get; set; }
}

public class ManagedUserViewModel
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
    public bool IsVerified { get; set; }
    public int? EmployeeId { get; set; }
    public int? DepartmentId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? LastLoginAtUtc { get; set; }
}

