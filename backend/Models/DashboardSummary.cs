namespace HrManagement.Backend.Models;

public class DepartmentHeadcountItem
{
    public int DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int EmployeeCount { get; set; }
    public decimal AnnualBudget { get; set; }
}

public class DashboardSummary
{
    public int TotalEmployees { get; set; }
    public int ActiveEmployees { get; set; }
    public int TotalDepartments { get; set; }
    public int PendingLeaveRequests { get; set; }
    public int TodayPresentCount { get; set; }
    public decimal TotalAnnualPayroll { get; set; }
    public List<DepartmentHeadcountItem> DepartmentBreakdown { get; set; } = [];
    public List<LeaveRequestViewModel> RecentLeaveRequests { get; set; } = [];
    public List<EmployeeViewModel> RecentHires { get; set; } = [];
}

