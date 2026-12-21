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
public class UsersController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.UserManage)]
    public ActionResult<IEnumerable<ManagedUserViewModel>> GetAll()
    {
        return Ok(store.GetManagedUsers());
    }

    [HttpPatch("{id:int}/role")]
    [HasPermission(PermissionKeys.UserManage)]
    public ActionResult<ManagedUserViewModel> UpdateRole(int id, [FromBody] UpdateUserRoleRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var actorRoleStr = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        Enum.TryParse<UserRole>(actorRoleStr, out var actorRole);
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);

        // Only SuperAdmin can assign SuperAdmin or modify another SuperAdmin account.
        if (request.Role == UserRole.SuperAdmin && actorRole != UserRole.SuperAdmin)
        {
            return Forbid();
        }

        var existing = store.FindUserById(id);
        if (existing is null) return NotFound();

        if (existing.Role == UserRole.SuperAdmin && actorRole != UserRole.SuperAdmin)
        {
            return Forbid();
        }

        var before = new { Role = existing.Role.ToString(), existing.EmployeeId, existing.DepartmentId };
        var updated = store.UpdateUserRole(id, request.Role, request.EmployeeId, request.DepartmentId);
        if (updated is null) return NotFound();

        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            actorRole.ToString(),
            "user.role_changed",
            "RBAC",
            "User",
            updated.Id.ToString(),
            before,
            new { Role = updated.Role.ToString(), updated.EmployeeId, updated.DepartmentId },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            request.Reason ?? $"Changed role from {before.Role} to {updated.Role}.");

        return Ok(updated);
    }

    [HttpPatch("{id:int}/status")]
    [HasPermission(PermissionKeys.UserManage)]
    public ActionResult<ManagedUserViewModel> UpdateStatus(int id, [FromBody] UpdateUserStatusRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var actorRoleStr = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        Enum.TryParse<UserRole>(actorRoleStr, out var actorRole);
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);

        if (id == actorId && !request.IsActive)
        {
            return BadRequest(new { message = "You cannot deactivate your own account." });
        }

        var existing = store.FindUserById(id);
        if (existing is null) return NotFound();

        if (existing.Role == UserRole.SuperAdmin && actorRole != UserRole.SuperAdmin)
        {
            return Forbid();
        }

        var before = new { existing.IsActive };
        var updated = store.UpdateUserStatus(id, request.IsActive);
        if (updated is null) return NotFound();

        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            actorRole.ToString(),
            request.IsActive ? "user.activated" : "user.deactivated",
            "RBAC",
            "User",
            updated.Id.ToString(),
            before,
            new { updated.IsActive },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            request.Reason);

        return Ok(updated);
    }
}

