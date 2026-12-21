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
public class RolesController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.RoleView)]
    public ActionResult<IEnumerable<RoleDefinition>> GetRoles()
    {
        return Ok(store.GetRoles());
    }

    [HttpGet("permissions")]
    [HasPermission(PermissionKeys.RoleView)]
    public ActionResult<IEnumerable<PermissionDefinition>> GetPermissions()
    {
        return Ok(store.GetPermissions());
    }

    [HttpPut("{id:int}/permissions")]
    [HasPermission(PermissionKeys.RoleManage)]
    public ActionResult<RoleDefinition> UpdatePermissions(int id, [FromBody] UpdateRolePermissionsRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var existing = store.GetRoleById(id);
        if (existing is null) return NotFound();

        if (string.Equals(existing.Code, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new { message = "Super Admin permissions cannot be restricted." });
        }

        var before = new { existing.Permissions };
        var updated = store.UpdateRolePermissions(id, request.Permissions);
        if (updated is null) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "role.permissions_updated",
            "RBAC",
            "Role",
            updated.Id.ToString(),
            before,
            new { updated.Permissions },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            $"Updated permissions for role {updated.Name}.");

        return Ok(updated);
    }
}

