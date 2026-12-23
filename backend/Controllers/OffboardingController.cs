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
[Route("api/offboarding")]
public class OffboardingController(
    OffboardingService service,
    HrDataStore store,
    PlatformModulesService notifications) : ControllerBase
{
    [HttpGet("overview")]
    [HasPermission(PermissionKeys.OffboardingView)]
    public IActionResult GetOverview(
        [FromQuery] OffboardingStatus? status,
        [FromQuery] string? search)
    {
        var actor = GetActor();
        return Ok(new
        {
            summary = service.GetSummary(actor.UserId, actor.Role, actor.CanManage, actor.CanClearance),
            items = service.GetRecords(actor.UserId, actor.Role, actor.CanManage, actor.CanClearance, status, search)
        });
    }

    [HttpGet("summary")]
    [HasPermission(PermissionKeys.OffboardingView)]
    public ActionResult<OffboardingDashboardSummary> GetSummary()
    {
        var actor = GetActor();
        return Ok(service.GetSummary(actor.UserId, actor.Role, actor.CanManage, actor.CanClearance));
    }

    [HttpGet]
    [HasPermission(PermissionKeys.OffboardingView)]
    public ActionResult<IEnumerable<OffboardingRecordViewModel>> GetAll(
        [FromQuery] OffboardingStatus? status,
        [FromQuery] string? search)
    {
        var actor = GetActor();
        return Ok(service.GetRecords(actor.UserId, actor.Role, actor.CanManage, actor.CanClearance, status, search));
    }

    [HttpGet("{id:int}")]
    [HasPermission(PermissionKeys.OffboardingView)]
    public IActionResult GetById(int id)
    {
        var record = service.GetRecordById(id);
        if (record is null) return NotFound();

        var actor = GetActor();
        if (!service.CanAccessRecord(record, actor.UserId, actor.Role, actor.CanManage, actor.CanClearance))
            return Forbid();

        var detail = service.GetDetail(id);
        if (detail is null) return NotFound();

        // Hide settlement amount from unauthorized roles
        var canViewSettlement = actor.CanManage ||
            store.GetPermissionsForRole(actor.Role).Contains(PermissionKeys.PayrollView, StringComparer.OrdinalIgnoreCase);
        if (!canViewSettlement)
        {
            detail.Record.FinalSettlementAmount = 0;
        }

        return Ok(detail);
    }

    [HttpPost]
    [HasPermission(PermissionKeys.OffboardingView)]
    public IActionResult Create([FromBody] CreateOffboardingRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var actor = GetActor();
        var (created, error, statusCode) = service.Create(request, actor.UserId, actor.CanManage);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("offboarding.created", "OffboardingRecord", created!.Id.ToString(), new { created.EmployeeId, created.Type, created.LastWorkingDay });
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [HasPermission(PermissionKeys.OffboardingManage)]
    public IActionResult Update(int id, [FromBody] UpdateOffboardingRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (updated, error, statusCode) = service.Update(id, request);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("offboarding.updated", "OffboardingRecord", id.ToString(), new { updated!.LastWorkingDay, updated.SettlementStatus });
        return Ok(updated);
    }

    [HttpPost("{id:int}/submit-approval")]
    [HasPermission(PermissionKeys.OffboardingView)]
    public IActionResult SubmitApproval(int id)
    {
        var actor = GetActor();
        var (updated, error, statusCode) = service.SubmitForApproval(id, actor.UserId, actor.CanManage);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("offboarding.submitted_for_approval", "OffboardingRecord", id.ToString(), new { updated!.ApprovalInstanceId });
        var emp = store.GetEmployeeById(updated.EmployeeId);
        notifications.NotifyEmployeeSafe(emp?.ManagerId, "Offboarding Approval Needed", "A resignation request has been submitted for review.", "Offboarding", updated.Id, $"/offboarding/{updated.Id}");
        return Ok(updated);
    }

    [HttpPost("{id:int}/review")]
    [HasPermission(PermissionKeys.OffboardingApprove)]
    public IActionResult Review(int id, [FromBody] ReviewOffboardingRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var actor = GetActor();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";

        var (updated, error, statusCode) = service.Review(id, request, actor.UserId, email, actor.Role);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit($"offboarding.{request.Action.ToString().ToLowerInvariant()}", "OffboardingRecord", id.ToString(), new { updated!.Status, request.Comment });
        notifications.NotifyEmployeeSafe(updated.EmployeeId, "Offboarding Request Updated", $"Your offboarding request status is now {updated.Status}.", "Offboarding", updated.Id, $"/offboarding/{updated.Id}");
        return Ok(updated);
    }

    [HttpPost("{id:int}/tasks")]
    [HasPermission(PermissionKeys.OffboardingManage)]
    public IActionResult AddTask(int id, [FromBody] CreateOffboardingTaskRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (task, error, statusCode) = service.AddTask(id, request);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("offboarding.task_added", "OffboardingTask", task!.Id.ToString(), new { offboardingId = id, task.Title, task.Category });
        return Ok(task);
    }

    [HttpPatch("{id:int}/tasks/{taskId:int}")]
    [HasPermission(PermissionKeys.OffboardingView)]
    public IActionResult UpdateTaskStatus(int id, int taskId, [FromBody] UpdateOffboardingTaskStatusRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var actor = GetActor();

        var existingTask = service.GetTaskById(id, taskId);
        if (existingTask is null) return NotFound();

        if (!actor.CanManage && !actor.CanClearance)
        {
            var scoped = store.GetScopedEmployeeIds(actor.UserId, actor.Role);
            var isAssigned = existingTask.AssignedToEmployeeId.HasValue &&
                             (scoped is null || scoped.Contains(existingTask.AssignedToEmployeeId.Value));
            if (!isAssigned)
                return Forbid();
        }

        var (updated, percent, error, statusCode) = service.UpdateTaskStatus(id, taskId, request, actor.UserId);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("offboarding.task_updated", "OffboardingTask", taskId.ToString(), new { offboardingId = id, status = updated!.Status.ToString(), percent });
        return Ok(new { task = updated, clearancePercent = percent });
    }

    [HttpPost("{id:int}/exit-interview")]
    [HasPermission(PermissionKeys.OffboardingView)]
    public IActionResult SaveExitInterview(int id, [FromBody] SaveExitInterviewRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var record = service.GetRecordById(id);
        if (record is null) return NotFound();

        var actor = GetActor();
        var ownEmpId = service.ResolveOwnEmployeeId(actor.UserId);
        if (!actor.CanManage && ownEmpId != record.EmployeeId)
            return Forbid();

        var (updated, error, statusCode) = service.SaveExitInterview(id, request, actor.UserId);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("offboarding.exit_interview_saved", "OffboardingRecord", id.ToString(), new { request.OverallExperienceRating, request.EligibleForRehire });
        return Ok(updated);
    }

    [HttpPost("{id:int}/complete")]
    [HasPermission(PermissionKeys.OffboardingManage)]
    public IActionResult Complete(int id, [FromBody] CompleteOffboardingRequest? request)
    {
        var actor = GetActor();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";
        var payload = request ?? new CompleteOffboardingRequest();

        var (updated, deactivatedNow, error, statusCode) = service.CompleteOffboarding(id, payload, actor.UserId, email);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("offboarding.completed", "OffboardingRecord", id.ToString(), new
        {
            updated!.Status,
            updated.AccountDeactivated,
            deactivatedNow,
            updated.SettlementStatus
        });
        return Ok(new { record = updated, accountDeactivatedNow = deactivatedNow });
    }

    private (int UserId, string Role, bool CanManage, bool CanApprove, bool CanClearance) GetActor()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var isSuper = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase);
        var perms = store.GetPermissionsForRole(role);
        return (
            uid,
            role,
            isSuper || perms.Contains(PermissionKeys.OffboardingManage, StringComparer.OrdinalIgnoreCase),
            isSuper || perms.Contains(PermissionKeys.OffboardingApprove, StringComparer.OrdinalIgnoreCase),
            isSuper || perms.Contains(PermissionKeys.OffboardingClearance, StringComparer.OrdinalIgnoreCase)
        );
    }

    private void Audit(string action, string entityType, string entityId, object? after = null)
    {
        var actor = GetActor();
        store.LogAudit(
            actor.UserId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            actor.Role,
            action,
            "Offboarding",
            entityType,
            entityId,
            null,
            after,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());
    }
}

