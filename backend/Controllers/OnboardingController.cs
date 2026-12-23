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
[Route("api/onboarding")]
public class OnboardingController(
    OnboardingService service,
    HrDataStore store,
    PlatformModulesService notifications) : ControllerBase
{
    [HttpGet("overview")]
    [HasPermission(PermissionKeys.OnboardingView)]
    public IActionResult GetOverview(
        [FromQuery] OnboardingStatus? status,
        [FromQuery] int? departmentId,
        [FromQuery] string? search)
    {
        var (uid, role, canManage) = GetActor();
        return Ok(new
        {
            summary = service.GetSummary(uid, role, canManage),
            items = service.GetRecords(uid, role, canManage, status, departmentId, search)
        });
    }

    [HttpGet("summary")]
    [HasPermission(PermissionKeys.OnboardingView)]
    public ActionResult<OnboardingDashboardSummary> GetSummary()
    {
        var (uid, role, canManage) = GetActor();
        return Ok(service.GetSummary(uid, role, canManage));
    }

    [HttpGet]
    [HasPermission(PermissionKeys.OnboardingView)]
    public ActionResult<IEnumerable<OnboardingRecordViewModel>> GetAll(
        [FromQuery] OnboardingStatus? status,
        [FromQuery] int? departmentId,
        [FromQuery] string? search)
    {
        var (uid, role, canManage) = GetActor();
        return Ok(service.GetRecords(uid, role, canManage, status, departmentId, search));
    }

    [HttpGet("{id:int}")]
    [HasPermission(PermissionKeys.OnboardingView)]
    public IActionResult GetById(int id)
    {
        var record = service.GetRecordById(id);
        if (record is null) return NotFound();

        var (uid, role, canManage) = GetActor();
        if (!service.CanAccessRecord(record, uid, role, canManage))
            return Forbid();

        var detail = service.GetDetail(id);
        if (detail is null) return NotFound();

        // Redact salary for users who cannot manage onboarding or view payroll
        var canViewSalary = canManage ||
            store.GetPermissionsForRole(role).Contains(PermissionKeys.EmployeeSalaryView, StringComparer.OrdinalIgnoreCase);
        if (!canViewSalary)
        {
            detail.Record.OfferedSalary = 0;
        }

        return Ok(detail);
    }

    [HttpPost]
    [HasPermission(PermissionKeys.OnboardingManage)]
    public IActionResult Create([FromBody] CreateOnboardingRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (uid, _, _) = GetActor();
        var (created, error, statusCode) = service.Create(request, uid);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("onboarding.created", "OnboardingRecord", created!.Id.ToString(), new { created.Email, created.DepartmentId, created.JoiningDate });
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [HasPermission(PermissionKeys.OnboardingManage)]
    public IActionResult Update(int id, [FromBody] UpdateOnboardingRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (updated, error, statusCode) = service.Update(id, request);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("onboarding.updated", "OnboardingRecord", id.ToString(), new { updated!.JobTitle, updated.JoiningDate });
        return Ok(updated);
    }

    [HttpPost("{id:int}/submit-approval")]
    [HasPermission(PermissionKeys.OnboardingManage)]
    public IActionResult SubmitApproval(int id)
    {
        var (uid, _, _) = GetActor();
        var (updated, error, statusCode) = service.SubmitForApproval(id, uid);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("onboarding.submitted_for_approval", "OnboardingRecord", id.ToString(), new { updated!.ApprovalInstanceId });
        notifications.NotifyEmployeeSafe(updated.ManagerId, "Onboarding Submitted", "An onboarding request is awaiting HR approval.", "Onboarding", updated.Id, $"/onboarding/{updated.Id}");
        return Ok(updated);
    }

    [HttpPost("{id:int}/review")]
    [HasPermission(PermissionKeys.OnboardingManage)]
    public IActionResult Review(int id, [FromBody] ReviewOnboardingRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (uid, role, _) = GetActor();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";

        var (updated, error, statusCode) = service.Review(id, request, uid, email, role);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit($"onboarding.{request.Action.ToString().ToLowerInvariant()}", "OnboardingRecord", id.ToString(), new { updated!.Status, request.Comment });
        notifications.NotifyUserSafe(updated.CreatedByUserId, "Onboarding Reviewed", $"Onboarding record #{updated.Id} was {request.Action.ToString().ToLowerInvariant()}.", "Onboarding", updated.Id, $"/onboarding/{updated.Id}");
        return Ok(updated);
    }

    [HttpPost("{id:int}/tasks")]
    [HasPermission(PermissionKeys.OnboardingManage)]
    public IActionResult AddTask(int id, [FromBody] CreateOnboardingTaskRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (task, error, statusCode) = service.AddTask(id, request);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("onboarding.task_added", "OnboardingTask", task!.Id.ToString(), new { onboardingId = id, task.Title, task.Category });
        return Ok(task);
    }

    [HttpPatch("{id:int}/tasks/{taskId:int}")]
    [HasPermission(PermissionKeys.OnboardingView)]
    public IActionResult UpdateTaskStatus(int id, int taskId, [FromBody] UpdateOnboardingTaskStatusRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (uid, role, canManage) = GetActor();

        var taskExisting = service.GetTaskById(id, taskId);
        if (taskExisting is null) return NotFound();

        if (!canManage)
        {
            var scoped = store.GetScopedEmployeeIds(uid, role);
            var isAssigned = taskExisting.AssignedToEmployeeId.HasValue &&
                             (scoped is null || scoped.Contains(taskExisting.AssignedToEmployeeId.Value));
            if (!isAssigned)
                return Forbid();
        }

        var (updated, percent, error, statusCode) = service.UpdateTaskStatus(id, taskId, request, uid);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("onboarding.task_status_updated", "OnboardingTask", taskId.ToString(), new { onboardingId = id, status = updated!.Status.ToString(), percent });
        return Ok(new { task = updated, completionPercent = percent });
    }

    [HttpDelete("{id:int}/tasks/{taskId:int}")]
    [HasPermission(PermissionKeys.OnboardingManage)]
    public IActionResult DeleteTask(int id, int taskId)
    {
        var (_, percent, error, statusCode) = service.DeleteTask(id, taskId);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("onboarding.task_deleted", "OnboardingTask", taskId.ToString(), new { onboardingId = id, percent });
        return Ok(new { deleted = true, completionPercent = percent });
    }

    [HttpPost("{id:int}/documents/{documentId:int}")]
    [HasPermission(PermissionKeys.OnboardingManage)]
    public IActionResult LinkDocument(int id, int documentId)
    {
        var (updated, error, statusCode) = service.LinkDocument(id, documentId);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("onboarding.document_linked", "OnboardingRecord", id.ToString(), new { documentId });
        return Ok(updated);
    }

    [HttpPost("{id:int}/complete-and-create-employee")]
    [HasPermission(PermissionKeys.OnboardingManage)]
    public IActionResult CompleteAndCreateEmployee(int id)
    {
        var (record, employee, error, statusCode) = service.CompleteAndCreateEmployee(id);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("onboarding.completed_employee_created", "OnboardingRecord", id.ToString(), new { createdEmployeeId = employee!.Id, employee.EmployeeCode });
        notifications.NotifyEmployeeSafe(record!.ManagerId, "Onboarding Completed", "A new team member onboarding has been completed.", "Onboarding", record.Id, $"/onboarding/{record.Id}", "Success");
        return Ok(new { record, employee });
    }

    private (int UserId, string Role, bool CanManage) GetActor()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var canManage = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                        store.GetPermissionsForRole(role).Contains(PermissionKeys.OnboardingManage, StringComparer.OrdinalIgnoreCase);
        return (uid, role, canManage);
    }

    private void Audit(string action, string entityType, string entityId, object? after = null)
    {
        var (uid, role, _) = GetActor();
        store.LogAudit(
            uid,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            role,
            action,
            "Onboarding",
            entityType,
            entityId,
            null,
            after,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());
    }
}

