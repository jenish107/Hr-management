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
[Route("api/workflows")]
public class ApprovalWorkflowsController(ApprovalWorkflowService workflowService, HrDataStore store) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.SettingsView)]
    public ActionResult<IEnumerable<ApprovalWorkflowViewModel>> GetAll([FromQuery] string? module)
    {
        return Ok(workflowService.GetWorkflows(module));
    }

    [HttpPost]
    [HasPermission(PermissionKeys.SettingsManage)]
    public ActionResult<ApprovalWorkflowViewModel> Create([FromBody] CreateWorkflowRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var created = workflowService.CreateWorkflow(request);

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        store.LogAudit(actorId, User.FindFirstValue(ClaimTypes.Email) ?? "system", User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "workflow.created", "Workflow", "ApprovalWorkflow", created.Id.ToString(),
            null, new { created.Name, created.Module, StepCount = created.Steps.Count },
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(created);
    }

    [HttpPatch("{id:int}/active")]
    [HasPermission(PermissionKeys.SettingsManage)]
    public ActionResult<ApprovalWorkflow> SetActive(int id, [FromQuery] bool isActive)
    {
        var updated = workflowService.SetWorkflowActive(id, isActive);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpGet("instances/{id:int}")]
    public IActionResult GetInstance(int id)
    {
        var instance = workflowService.GetInstanceById(id);
        if (instance is null) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var perms = store.GetPermissionsForRole(role);
        var isPrivileged = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                           perms.Contains(PermissionKeys.SettingsView, StringComparer.OrdinalIgnoreCase) ||
                           perms.Contains(PermissionKeys.LeaveApprove, StringComparer.OrdinalIgnoreCase) ||
                           perms.Contains(PermissionKeys.ExpenseApprove, StringComparer.OrdinalIgnoreCase) ||
                           perms.Contains(PermissionKeys.PayrollApprove, StringComparer.OrdinalIgnoreCase);

        if (!isPrivileged && instance.RequesterUserId != actorId)
        {
            var scoped = store.GetScopedEmployeeIds(actorId, role);
            if (!instance.RequesterEmployeeId.HasValue || (scoped is not null && !scoped.Contains(instance.RequesterEmployeeId.Value)))
            {
                return Forbid();
            }
        }

        var actions = workflowService.GetInstanceActions(id);
        return Ok(new { instance, actions });
    }

    [HttpPost("instances/{id:int}/action")]
    public IActionResult PerformAction(int id, [FromBody] ApprovalActionRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);

        var (updated, error, statusCode) = workflowService.PerformAction(id, request.Action, actorId, email, role, request.Comment);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        store.LogAudit(actorId, email, role,
            $"workflow.{request.Action.ToString().ToLowerInvariant()}", "Workflow", "ApprovalInstance", id.ToString(),
            null, new { updated!.Status, updated.CurrentStepOrder, request.Comment },
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());

        return Ok(updated);
    }
}

