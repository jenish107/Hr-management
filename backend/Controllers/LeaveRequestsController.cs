using System.Security.Claims;
using HrManagement.Backend.Authorization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using HrManagement.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Authorize]
[Route("api/leaves")]
public class LeaveRequestsController(
    HrDataStore store,
    LeaveManagementService leaveService,
    ApprovalWorkflowService workflowService) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.LeaveView)]
    public ActionResult<IEnumerable<LeaveRequestViewModel>> GetAll(
        [FromQuery] LeaveStatus? status,
        [FromQuery] int? employeeId)
    {
        var (userId, roleCode) = GetActor();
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
        var (userId, roleCode) = GetActor();
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        if (scopedIds is not null && !scopedIds.Contains(request.EmployeeId))
        {
            return Forbid();
        }

        var (created, error) = store.CreateLeaveRequest(request);
        if (error is not null) return BadRequest(new { message = error });
        return Ok(created);
    }

    [HttpPost("apply")]
    [HasPermission(PermissionKeys.LeaveApply)]
    public IActionResult ApplyExtended([FromBody] ApplyLeaveExtendedRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (userId, roleCode) = GetActor();
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        if (scopedIds is not null && !scopedIds.Contains(request.EmployeeId))
        {
            return Forbid();
        }

        var (leave, error, statusCode) = leaveService.ApplyLeave(request, userId);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        store.LogAudit(userId, User.FindFirstValue(ClaimTypes.Email) ?? "system", roleCode,
            "leave.applied", "Leaves", "LeaveRequest", leave!.Id.ToString(),
            null, new { leave.EmployeeId, leave.LeaveType, leave.StartDate, leave.EndDate, leave.CalculatedDays, leave.ApprovalInstanceId },
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(leave);
    }

    [HttpPost("{id:int}/cancel")]
    [HasPermission(PermissionKeys.LeaveApply)]
    public IActionResult Cancel(int id)
    {
        var (userId, roleCode) = GetActor();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";
        var (leave, error, statusCode) = leaveService.CancelLeave(id, userId, email, roleCode);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        store.LogAudit(userId, email, roleCode, "leave.cancelled", "Leaves", "LeaveRequest", id.ToString(),
            null, null, HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(leave);
    }

    [HttpPatch("{id:int}/review")]
    [HasPermission(PermissionKeys.LeaveApprove)]
    public ActionResult<LeaveRequestViewModel> Review(int id, [FromBody] ReviewLeaveRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (updated, error) = store.ReviewLeaveRequestAtomic(id, request);
        if (error is not null) return Conflict(new { message = error });
        if (updated is null) return NotFound();

        var (actorId, roleCode) = GetActor();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";

        // Update linked balance & workflow instance if present
        leaveService.FinalizeLeaveBalance(updated, approved: request.Status == LeaveStatus.Approved);
        if (updated.ApprovalInstanceId.HasValue)
        {
            var wfAction = request.Status == LeaveStatus.Approved ? ApprovalActionType.Approved : ApprovalActionType.Rejected;
            workflowService.PerformAction(updated.ApprovalInstanceId.Value, wfAction, actorId, email, roleCode, request.ReviewerNote);
        }

        store.LogAudit(actorId, email, roleCode, "leave.reviewed", "Leaves", "LeaveRequest", updated.Id.ToString(),
            new { Status = nameof(LeaveStatus.Pending) },
            new { Status = updated.Status.ToString(), updated.ReviewedBy, updated.ReviewerNote },
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(updated);
    }

    // --- Leave Types, Balances & Holidays ---
    [HttpGet("types")]
    [HasPermission(PermissionKeys.LeaveView)]
    public ActionResult<IEnumerable<LeaveTypeDefinition>> GetTypes() => Ok(leaveService.GetLeaveTypes());

    [HttpPost("types")]
    [HasPermission(PermissionKeys.SettingsManage)]
    public ActionResult<LeaveTypeDefinition> CreateType([FromBody] LeaveTypeDefinition request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (created, error) = leaveService.CreateLeaveType(request);
        if (error is not null) return Conflict(new { message = error });
        return Ok(created);
    }

    [HttpGet("balances")]
    [HasPermission(PermissionKeys.LeaveView)]
    public ActionResult<IEnumerable<LeaveBalance>> GetBalances([FromQuery] int? employeeId, [FromQuery] int? year)
    {
        var (userId, roleCode) = GetActor();
        var targetEmpId = employeeId ?? store.FindUserById(userId)?.EmployeeId;
        if (!targetEmpId.HasValue) return Ok(Array.Empty<LeaveBalance>());

        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        if (scopedIds is not null && !scopedIds.Contains(targetEmpId.Value))
        {
            return Forbid();
        }

        return Ok(leaveService.GetOrInitBalances(targetEmpId.Value, year ?? DateTime.UtcNow.Year));
    }

    [HttpGet("holidays")]
    [HasPermission(PermissionKeys.LeaveView)]
    public ActionResult<IEnumerable<HolidayRecord>> GetHolidays([FromQuery] int? year) =>
        Ok(leaveService.GetHolidays(year));

    [HttpPost("holidays")]
    [HasPermission(PermissionKeys.SettingsManage)]
    public ActionResult<HolidayRecord> CreateHoliday([FromBody] HolidayRecord request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        return Ok(leaveService.CreateHoliday(request));
    }

    [HttpDelete("holidays/{id:int}")]
    [HasPermission(PermissionKeys.SettingsManage)]
    public IActionResult DeleteHoliday(int id) => leaveService.DeleteHoliday(id) ? NoContent() : NotFound();

    private (int UserId, string RoleCode) GetActor()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var roleCode = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        return (userId, roleCode);
    }
}
