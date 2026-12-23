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
[Route("api/helpdesk")]
public class HelpdeskController(
    HelpdeskService service,
    HrDataStore store,
    PlatformModulesService notifications) : ControllerBase
{
    [HttpGet("overview")]
    [HasPermission(PermissionKeys.HelpdeskView)]
    public IActionResult GetOverview(
        [FromQuery] HelpdeskStatus? status,
        [FromQuery] HelpdeskCategory? category,
        [FromQuery] HelpdeskPriority? priority,
        [FromQuery] string? search)
    {
        var actor = GetActor();
        var canAll = actor.CanManage || actor.CanAssign;
        return Ok(new
        {
            summary = service.GetSummary(actor.UserId, canAll, actor.CanInternalNote),
            items = service.GetTickets(actor.UserId, canAll, actor.CanInternalNote, status, category, priority, search)
        });
    }

    [HttpGet("summary")]
    [HasPermission(PermissionKeys.HelpdeskView)]
    public ActionResult<HelpdeskDashboardSummary> GetSummary()
    {
        var actor = GetActor();
        return Ok(service.GetSummary(actor.UserId, actor.CanManage || actor.CanAssign, actor.CanInternalNote));
    }

    [HttpGet]
    [HasPermission(PermissionKeys.HelpdeskView)]
    public ActionResult<IEnumerable<HelpdeskTicketViewModel>> GetAll(
        [FromQuery] HelpdeskStatus? status,
        [FromQuery] HelpdeskCategory? category,
        [FromQuery] HelpdeskPriority? priority,
        [FromQuery] string? search)
    {
        var actor = GetActor();
        return Ok(service.GetTickets(
            actor.UserId,
            actor.CanManage || actor.CanAssign,
            actor.CanInternalNote,
            status,
            category,
            priority,
            search));
    }

    [HttpGet("{id:int}")]
    [HasPermission(PermissionKeys.HelpdeskView)]
    public IActionResult GetById(int id)
    {
        var ticket = service.GetTicketById(id);
        if (ticket is null) return NotFound();

        var actor = GetActor();
        if (!service.CanAccessTicket(ticket, actor.UserId, actor.CanManage || actor.CanAssign))
            return Forbid();

        var detail = service.GetDetail(id, actor.CanInternalNote);
        return detail is null ? NotFound() : Ok(detail);
    }

    [HttpPost]
    [HasPermission(PermissionKeys.HelpdeskCreate)]
    public IActionResult Create([FromBody] CreateHelpdeskTicketRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var actor = GetActor();
        var created = service.CreateTicket(request, actor.UserId);

        Audit("helpdesk.ticket_created", "HelpdeskTicket", created.Id.ToString(), new { created.TicketNumber, created.Category, created.Priority });
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [HasPermission(PermissionKeys.HelpdeskView)]
    public IActionResult Update(int id, [FromBody] UpdateHelpdeskTicketRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var existing = service.GetTicketById(id);
        if (existing is null) return NotFound();

        var actor = GetActor();
        if (!actor.CanManage && existing.CreatedByUserId != actor.UserId)
            return Forbid();

        var (updated, error, statusCode) = service.UpdateTicket(id, request);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("helpdesk.ticket_updated", "HelpdeskTicket", id.ToString(), new { updated!.Category, updated.Priority });
        return Ok(updated);
    }

    [HttpPost("{id:int}/assign")]
    [HasPermission(PermissionKeys.HelpdeskAssign)]
    public IActionResult Assign(int id, [FromBody] AssignHelpdeskTicketRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (updated, error, statusCode) = service.AssignTicket(id, request.AssignedToEmployeeId);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("helpdesk.ticket_assigned", "HelpdeskTicket", id.ToString(), new { request.AssignedToEmployeeId, updated!.AssignedToName });
        notifications.NotifyEmployeeSafe(request.AssignedToEmployeeId, "Ticket Assigned", $"Helpdesk ticket {updated.TicketNumber} has been assigned to you.", "Helpdesk", updated.Id, $"/helpdesk/{updated.Id}");
        notifications.NotifyUserSafe(updated.CreatedByUserId, "Ticket Assigned", $"Your ticket {updated.TicketNumber} has been assigned to HR.", "Helpdesk", updated.Id, $"/helpdesk/{updated.Id}");
        return Ok(updated);
    }

    [HttpPost("{id:int}/messages")]
    [HasPermission(PermissionKeys.HelpdeskView)]
    public IActionResult AddMessage(int id, [FromBody] AddHelpdeskMessageRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var ticket = service.GetTicketById(id);
        if (ticket is null) return NotFound();

        var actor = GetActor();
        if (!service.CanAccessTicket(ticket, actor.UserId, actor.CanManage || actor.CanAssign))
            return Forbid();

        var name = User.FindFirstValue(ClaimTypes.Name) ?? "User";
        var (msg, error, statusCode) = service.AddMessage(id, request, actor.UserId, name, actor.Role, isInternalNote: false);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        if (ticket.CreatedByUserId != actor.UserId)
        {
            notifications.NotifyUserSafe(ticket.CreatedByUserId, "New Helpdesk Reply", $"There is a new reply on ticket {ticket.TicketNumber}.", "Helpdesk", ticket.Id, $"/helpdesk/{ticket.Id}");
        }
        else if (ticket.AssignedToEmployeeId.HasValue)
        {
            notifications.NotifyEmployeeSafe(ticket.AssignedToEmployeeId.Value, "New Helpdesk Reply", $"Employee replied on ticket {ticket.TicketNumber}.", "Helpdesk", ticket.Id, $"/helpdesk/{ticket.Id}");
        }

        return Ok(msg);
    }

    [HttpPost("{id:int}/internal-notes")]
    [HasPermission(PermissionKeys.HelpdeskInternalNote)]
    public IActionResult AddInternalNote(int id, [FromBody] AddHelpdeskMessageRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var actor = GetActor();
        var name = User.FindFirstValue(ClaimTypes.Name) ?? "HR";

        var (msg, error, statusCode) = service.AddMessage(id, request, actor.UserId, name, actor.Role, isInternalNote: true);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("helpdesk.internal_note_added", "HelpdeskMessage", msg!.Id.ToString(), new { ticketId = id });
        return Ok(msg);
    }

    [HttpPatch("{id:int}/status")]
    [HasPermission(PermissionKeys.HelpdeskManage)]
    public IActionResult UpdateStatus(int id, [FromBody] UpdateHelpdeskStatusRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (updated, error, statusCode) = service.UpdateStatus(id, request.Status, request.ResolutionSummary);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("helpdesk.status_updated", "HelpdeskTicket", id.ToString(), new { status = updated!.Status.ToString() });
        notifications.NotifyUserSafe(updated.CreatedByUserId, "Ticket Status Updated", $"Ticket {updated.TicketNumber} is now {updated.Status}.", "Helpdesk", updated.Id, $"/helpdesk/{updated.Id}");
        return Ok(updated);
    }

    [HttpPost("{id:int}/attachments")]
    [HasPermission(PermissionKeys.HelpdeskView)]
    public IActionResult LinkAttachment(int id, [FromBody] LinkHelpdeskAttachmentRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var ticket = service.GetTicketById(id);
        if (ticket is null) return NotFound();

        var actor = GetActor();
        if (!service.CanAccessTicket(ticket, actor.UserId, actor.CanManage || actor.CanAssign))
            return Forbid();

        var canManageDocs = actor.CanManage ||
            store.GetPermissionsForRole(actor.Role).Contains(PermissionKeys.DocumentManage, StringComparer.OrdinalIgnoreCase);

        var (updated, error, statusCode) = service.LinkAttachment(id, request.DocumentId, actor.UserId, canManageDocs);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("helpdesk.attachment_linked", "HelpdeskTicket", id.ToString(), new { request.DocumentId });
        return Ok(updated);
    }

    [HttpPost("{id:int}/close")]
    [HasPermission(PermissionKeys.HelpdeskManage)]
    public IActionResult Close(int id, [FromBody] UpdateHelpdeskStatusRequest? request)
    {
        var (updated, error, statusCode) = service.UpdateStatus(id, HelpdeskStatus.Closed, request?.ResolutionSummary);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("helpdesk.ticket_closed", "HelpdeskTicket", id.ToString(), new { updated!.Status });
        notifications.NotifyUserSafe(updated.CreatedByUserId, "Ticket Closed", $"Your helpdesk ticket {updated.TicketNumber} has been closed.", "Helpdesk", updated.Id, $"/helpdesk/{updated.Id}", "Success");
        return Ok(updated);
    }

    [HttpPost("{id:int}/reopen")]
    [HasPermission(PermissionKeys.HelpdeskView)]
    public IActionResult Reopen(int id)
    {
        var ticket = service.GetTicketById(id);
        if (ticket is null) return NotFound();

        var actor = GetActor();
        if (!actor.CanManage && ticket.CreatedByUserId != actor.UserId)
            return Forbid();

        var (updated, error, statusCode) = service.UpdateStatus(id, HelpdeskStatus.Reopened, null);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Audit("helpdesk.ticket_reopened", "HelpdeskTicket", id.ToString(), new { updated!.Status });
        return Ok(updated);
    }

    private (int UserId, string Role, bool CanManage, bool CanAssign, bool CanInternalNote) GetActor()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var isSuper = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase);
        var perms = store.GetPermissionsForRole(role);
        return (
            uid,
            role,
            isSuper || perms.Contains(PermissionKeys.HelpdeskManage, StringComparer.OrdinalIgnoreCase),
            isSuper || perms.Contains(PermissionKeys.HelpdeskAssign, StringComparer.OrdinalIgnoreCase),
            isSuper || perms.Contains(PermissionKeys.HelpdeskInternalNote, StringComparer.OrdinalIgnoreCase)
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
            "Helpdesk",
            entityType,
            entityId,
            null,
            after,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());
    }
}

