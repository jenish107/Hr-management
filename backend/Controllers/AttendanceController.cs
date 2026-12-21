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
public class AttendanceController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.AttendanceView)]
    public ActionResult<IEnumerable<AttendanceViewModel>> GetAll(
        [FromQuery] DateOnly? date,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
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

            var records = store.GetAttendance(date, startDate, endDate, employeeId)
                .Where(a => scopedIds.Contains(a.EmployeeId))
                .ToList();
            return Ok(records);
        }

        return Ok(store.GetAttendance(date, startDate, endDate, employeeId));
    }

    [HttpPost]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public ActionResult<AttendanceViewModel> Record([FromBody] AttendanceRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (record, error) = store.UpsertAttendance(request);
        if (error is not null) return BadRequest(new { message = error });

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "attendance.upserted",
            "Attendance",
            "AttendanceRecord",
            record!.Id.ToString(),
            null,
            new { record.EmployeeId, record.Date, record.CheckInTime, record.CheckOutTime, record.Status },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return Ok(record);
    }

    [HttpPost("self")]
    public IActionResult RecordSelf()
    {
        var email = User.FindFirstValue(ClaimTypes.Email);
        var fullName = User.FindFirstValue(ClaimTypes.Name) ?? "Employee";
        if (string.IsNullOrWhiteSpace(email))
        {
            return Unauthorized(new { message = "User email claim is missing." });
        }

        var (record, action) = store.SelfRecordAttendance(email, fullName);
        return Ok(new { action, record });
    }

    [HttpDelete("{id:int}")]
    [HasPermission(PermissionKeys.AttendanceManage)]
    public IActionResult Delete(int id)
    {
        var deleted = store.DeleteAttendance(id);
        if (!deleted) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "attendance.deleted",
            "Attendance",
            "AttendanceRecord",
            id.ToString(),
            null,
            null,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return NoContent();
    }
}
