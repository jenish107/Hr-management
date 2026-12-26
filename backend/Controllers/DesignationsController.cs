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
public class DesignationsController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.EmployeeView)]
    public async Task<ActionResult<IEnumerable<DesignationViewModel>>> GetAll(
        [FromQuery] int? departmentId,
        CancellationToken cancellationToken = default)
    {
        return Ok(await store.GetDesignationsAsync(departmentId, cancellationToken));
    }

    [HttpGet("{id:int}")]
    [HasPermission(PermissionKeys.EmployeeView)]
    public ActionResult<DesignationViewModel> GetById(int id)
    {
        var desig = store.GetDesignationById(id);
        return desig is null ? NotFound() : Ok(desig);
    }

    [HttpPost]
    [HasPermission(PermissionKeys.DepartmentManage)]
    public ActionResult<DesignationViewModel> Create([FromBody] DesignationRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (created, error) = store.CreateDesignation(request);
        if (error is not null) return Conflict(new { message = error });

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(actorId, User.FindFirstValue(ClaimTypes.Email) ?? "system", User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "designation.created", "Employees", "Designation", created!.Id.ToString(), null, created,
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [HasPermission(PermissionKeys.DepartmentManage)]
    public ActionResult<DesignationViewModel> Update(int id, [FromBody] DesignationRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var before = store.GetDesignationById(id);
        var (updated, error) = store.UpdateDesignation(id, request);
        if (error is not null) return Conflict(new { message = error });
        if (updated is null) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(actorId, User.FindFirstValue(ClaimTypes.Email) ?? "system", User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "designation.updated", "Employees", "Designation", updated.Id.ToString(), before, updated,
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [HasPermission(PermissionKeys.DepartmentManage)]
    public IActionResult Delete(int id)
    {
        var before = store.GetDesignationById(id);
        var (deleted, error) = store.DeleteDesignation(id);
        if (error is not null) return Conflict(new { message = error });
        if (!deleted) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(actorId, User.FindFirstValue(ClaimTypes.Email) ?? "system", User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "designation.deleted", "Employees", "Designation", id.ToString(), before, null,
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return NoContent();
    }
}

