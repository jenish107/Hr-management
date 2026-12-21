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
    public ActionResult<IEnumerable<LeaveRequestViewModel>> GetAll(
        [FromQuery] LeaveStatus? status,
        [FromQuery] int? employeeId)
    {
        return Ok(store.GetLeaveRequests(status, employeeId));
    }

    [HttpPost]
    public ActionResult<LeaveRequestViewModel> Create([FromBody] CreateLeaveRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (created, error) = store.CreateLeaveRequest(request);
        if (error is not null) return BadRequest(new { message = error });

        return Ok(created);
    }

    [HttpPatch("{id:int}/review")]
    [Authorize(Roles = nameof(UserRole.HR))]
    public ActionResult<LeaveRequestViewModel> Review(int id, [FromBody] ReviewLeaveRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var updated = store.ReviewLeaveRequest(id, request);
        return updated is null ? NotFound() : Ok(updated);
    }
}

