using System.Security.Claims;
using HrManagement.Backend.Authorization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class DashboardController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<DashboardSummary> GetSummary()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var roleCode = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var summary = store.GetDashboardSummary();

        var canViewPayroll = string.Equals(roleCode, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                             store.GetPermissionsForRole(roleCode).Contains(PermissionKeys.PayrollView, StringComparer.OrdinalIgnoreCase);

        if (!canViewPayroll)
        {
            summary.TotalAnnualPayroll = 0;
        }

        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        if (scopedIds is not null)
        {
            summary.RecentLeaveRequests = summary.RecentLeaveRequests
                .Where(l => scopedIds.Contains(l.EmployeeId))
                .ToList();
            summary.RecentHires = summary.RecentHires
                .Where(e => scopedIds.Contains(e.Id))
                .Select(e =>
                {
                    if (!canViewPayroll) e.Salary = 0;
                    return e;
                })
                .ToList();
        }

        return Ok(summary);
    }
}
