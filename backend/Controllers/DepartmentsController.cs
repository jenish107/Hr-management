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
public class DepartmentsController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.DepartmentView)]
    public async Task<ActionResult<IEnumerable<DepartmentViewModel>>> GetAll(CancellationToken cancellationToken = default)
    {
        return Ok(await store.GetDepartmentsAsync(cancellationToken));
    }

    [HttpGet("{id:int}")]
    [HasPermission(PermissionKeys.DepartmentView)]
    public ActionResult<DepartmentViewModel> GetById(int id)
    {
        var department = store.GetDepartmentById(id);
        return department is null ? NotFound() : Ok(department);
    }

    [HttpPost]
    [HasPermission(PermissionKeys.DepartmentManage)]
    public ActionResult<DepartmentViewModel> Create([FromBody] DepartmentRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var created = store.CreateDepartment(request);

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "department.created",
            "Departments",
            "Department",
            created.Id.ToString(),
            null,
            created,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [HasPermission(PermissionKeys.DepartmentManage)]
    public ActionResult<DepartmentViewModel> Update(int id, [FromBody] DepartmentRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var before = store.GetDepartmentById(id);
        var updated = store.UpdateDepartment(id, request);
        if (updated is null) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "department.updated",
            "Departments",
            "Department",
            updated.Id.ToString(),
            before,
            updated,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [HasPermission(PermissionKeys.DepartmentManage)]
    public IActionResult Delete(int id)
    {
        var before = store.GetDepartmentById(id);
        var (deleted, error) = store.DeleteDepartment(id);
        if (error is not null) return Conflict(new { message = error });
        if (!deleted) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "department.deleted",
            "Departments",
            "Department",
            id.ToString(),
            before,
            null,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return NoContent();
    }
}
