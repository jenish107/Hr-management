using System.Security.Claims;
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
    public ActionResult<IEnumerable<AttendanceViewModel>> GetAll(
        [FromQuery] DateOnly? date,
        [FromQuery] DateOnly? startDate,
        [FromQuery] DateOnly? endDate,
        [FromQuery] int? employeeId)
    {
        return Ok(store.GetAttendance(date, startDate, endDate, employeeId));
    }

    [HttpPost]
    [Authorize(Roles = nameof(UserRole.HR))]
    public ActionResult<AttendanceViewModel> Record([FromBody] AttendanceRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (record, error) = store.UpsertAttendance(request);
        if (error is not null) return BadRequest(new { message = error });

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
    [Authorize(Roles = nameof(UserRole.HR))]
    public IActionResult Delete(int id)
    {
        return store.DeleteAttendance(id) ? NoContent() : NotFound();
    }
}
