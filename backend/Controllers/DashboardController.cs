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
    public async Task<ActionResult<DashboardSummary>> GetSummary(CancellationToken cancellationToken = default)
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var roleCode = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var isSuperAdmin = string.Equals(roleCode, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase);

        var scopedIdsTask = store.GetScopedEmployeeIdsAsync(userId, roleCode, cancellationToken);
        var permsTask = isSuperAdmin
            ? Task.FromResult(new List<string>())
            : store.GetPermissionsForRoleAsync(roleCode, cancellationToken);

        await Task.WhenAll(scopedIdsTask, permsTask);

        var canViewPayroll = isSuperAdmin ||
            permsTask.Result.Contains(PermissionKeys.PayrollView, StringComparer.OrdinalIgnoreCase);

        var summary = await store.GetDashboardSummaryAsync(
            scopedEmployeeIds: scopedIdsTask.Result,
            canViewPayroll: canViewPayroll,
            cancellationToken: cancellationToken);

        return Ok(summary);
    }
}
