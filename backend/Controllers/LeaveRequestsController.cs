using System.Security.Claims;
using HrManagement.Backend.Authorization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Authorize]
[Route("api/leaves")]
public class LeaveRequestsController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.LeaveView)]
    public ActionResult<IEnumerable<LeaveRequestViewModel>> GetAll(
        [FromQuery] LeaveStatus? status,
        [FromQuery] int? employeeId)
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var roleCode = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);

        if (scopedIds is not null)
        {
            if (employeeId.HasValue && !scopedIds.Contains(employeeId.Value))
            {
                return Forbid();
            }

            var leaves = store.GetLeaveRequests(status, employeeId)
                .Where(l => scopedIds.Contains(l.EmployeeId))
                .ToList();
            return Ok(leaves);
        }

        return Ok(store.GetLeaveRequests(status, employeeId));
    }

    [HttpPost]
    [HasPermission(PermissionKeys.LeaveApply)]
    public ActionResult<LeaveRequestViewModel> Create([FromBody] CreateLeaveRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var roleCode = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);

        // Prevent IDOR: non-HR/SuperAdmin users can only submit leave requests for themselves.
        if (string.Equals(roleCode, nameof(UserRole.Employee), StringComparison.OrdinalIgnoreCase) &&
            (scopedIds is null || !scopedIds.Contains(request.EmployeeId)))
        {
            return Forbid();
        }
        if (scopedIds is not null && !scopedIds.Contains(request.EmployeeId))
        {
            return Forbid();
        }

        var (created, error) = store.CreateLeaveRequest(request);
        if (error is not null) return BadRequest(new { message = error });

        return Ok(created);
    }

    [HttpPatch("{id:int}/review")]
    [HasPermission(PermissionKeys.LeaveApprove)]
    public ActionResult<LeaveRequestViewModel> Review(int id, [FromBody] ReviewLeaveRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (updated, error) = store.ReviewLeaveRequestAtomic(id, request);
        if (error is not null) return Conflict(new { message = error });
        if (updated is null) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "leave.reviewed",
            "Leaves",
            "LeaveRequest",
            updated.Id.ToString(),
            new { Status = nameof(LeaveStatus.Pending) },
            new { Status = updated.Status.ToString(), updated.ReviewedBy, updated.ReviewerNote },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return Ok(updated);
    }
}
