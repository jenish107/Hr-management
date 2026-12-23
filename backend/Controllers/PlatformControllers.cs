using System.Security.Claims;
using HrManagement.Backend.Authorization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using HrManagement.Backend.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

// === Phase 13 / E: Notifications & Real-Time SSE ===
[ApiController]
[Authorize]
[Route("api/notifications")]
public class NotificationsController(
    PlatformModulesService service,
    NotificationStreamService streamService) : ControllerBase
{
    [HttpGet("overview")]
    public IActionResult GetOverview([FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        var uid = GetUserId();
        return Ok(new
        {
            unreadCount = service.GetUnreadCount(uid),
            items = service.GetUserNotifications(uid, page, pageSize),
            announcements = service.GetAnnouncements()
        });
    }

    [HttpGet]
    public IActionResult GetMine([FromQuery] int page = 1, [FromQuery] int pageSize = 50)
    {
        var uid = GetUserId();
        return Ok(new
        {
            unreadCount = service.GetUnreadCount(uid),
            items = service.GetUserNotifications(uid, page, pageSize)
        });
    }

    [HttpGet("unread-count")]
    public IActionResult GetUnreadCount()
    {
        return Ok(new { unreadCount = service.GetUnreadCount(GetUserId()) });
    }

    [HttpPatch("{id:int}/read")]
    public IActionResult MarkRead(int id)
    {
        var updated = service.MarkRead(id, GetUserId());
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpPatch("read-all")]
    [HttpPost("read-all")]
    public IActionResult MarkAllRead() => Ok(new { updated = service.MarkAllRead(GetUserId()) });

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        return service.DeleteNotification(id, GetUserId()) ? Ok(new { deleted = true }) : NotFound();
    }

    [HttpGet("stream")]
    public async Task Stream(CancellationToken cancellationToken)
    {
        // Strictly derive user identity from authenticated claims (never query params).
        var uid = GetUserId();
        if (uid <= 0)
        {
            Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        Response.Headers["Content-Type"] = "text/event-stream; charset=utf-8";
        Response.Headers["Cache-Control"] = "no-cache, no-store";
        Response.Headers["Connection"] = "keep-alive";
        Response.Headers["X-Accel-Buffering"] = "no";

        var (connectionId, reader) = streamService.Subscribe(uid);
        try
        {
            await Response.WriteAsync("event: connected\ndata: {\"status\":\"ok\"}\n\n", cancellationToken);
            await Response.Body.FlushAsync(cancellationToken);

            var jsonOptions = new System.Text.Json.JsonSerializerOptions
            {
                PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase
            };

            while (!cancellationToken.IsCancellationRequested)
            {
                using var heartbeatCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                heartbeatCts.CancelAfter(TimeSpan.FromSeconds(25));

                try
                {
                    if (await reader.WaitToReadAsync(heartbeatCts.Token))
                    {
                        while (reader.TryRead(out var notification))
                        {
                            var json = System.Text.Json.JsonSerializer.Serialize(notification, jsonOptions);
                            await Response.WriteAsync($"event: notification\ndata: {json}\n\n", cancellationToken);
                        }
                        await Response.Body.FlushAsync(cancellationToken);
                    }
                    else
                    {
                        break;
                    }
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    await Response.WriteAsync(": heartbeat\n\n", cancellationToken);
                    await Response.Body.FlushAsync(cancellationToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal client disconnect.
        }
        finally
        {
            streamService.Unsubscribe(uid, connectionId);
        }
    }

    [HttpPost("send")]
    [HasPermission(PermissionKeys.SettingsManage)]
    public IActionResult Send([FromQuery] int recipientUserId, [FromQuery] string title, [FromQuery] string message, [FromQuery] string category = "System")
    {
        return Ok(service.CreateNotification(recipientUserId, title, message, category));
    }

    [HttpGet("announcements")]
    public ActionResult<IEnumerable<AnnouncementRecord>> GetAnnouncements() => Ok(service.GetAnnouncements());

    [HttpPost("announcements")]
    [HasPermission(PermissionKeys.SettingsManage)]
    public ActionResult<AnnouncementRecord> CreateAnnouncement([FromBody] AnnouncementRecord a)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        a.CreatedByUserId = GetUserId();
        a.CreatedByName = User.FindFirstValue(ClaimTypes.Name) ?? "Admin";
        return Ok(service.CreateAnnouncement(a));
    }

    private int GetUserId()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        return uid;
    }
}

// === Phase 14: Documents ===
[ApiController]
[Authorize]
[Route("api/documents")]
public class DocumentsController(PlatformModulesService service, HrDataStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<IEnumerable<DocumentMetadata>> GetAll([FromQuery] string? category)
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var scoped = store.GetScopedEmployeeIds(uid, role);
        return Ok(service.GetDocuments(scoped, category));
    }

    [HttpPost("upload")]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Upload(
        IFormFile file,
        [FromForm] string title = "",
        [FromForm] string category = "Policy",
        [FromForm] int? employeeId = null,
        [FromForm] DateOnly? expiryDate = null)
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var scoped = store.GetScopedEmployeeIds(uid, role);
        var canManageDocs = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                            store.GetPermissionsForRole(role).Contains(PermissionKeys.DocumentManage, StringComparer.OrdinalIgnoreCase);

        if (employeeId.HasValue)
        {
            if (scoped is not null && !scoped.Contains(employeeId.Value))
            {
                return Forbid();
            }
        }
        else if (!canManageDocs)
        {
            return Forbid();
        }

        var (doc, error) = await service.UploadDocumentAsync(file, title, category, employeeId, expiryDate, uid);
        if (error is not null) return BadRequest(new { message = error });

        RecruitmentController.Audit(User, store, "document.uploaded", "Documents", "Document", doc!.Id.ToString(), new { doc.OriginalFileName, doc.Category, doc.SizeBytes });
        if (employeeId.HasValue)
        {
            service.NotifyEmployeeSafe(employeeId.Value, "New Document Uploaded", $"A new document ({doc.Category}) has been uploaded to your profile.", "Documents", doc.Id, "/documents");
        }
        return Ok(doc);
    }

    [HttpGet("{id:int}/download")]
    public IActionResult Download(int id)
    {
        var meta = service.GetDocumentById(id);
        if (meta is null) return NotFound();

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var scoped = store.GetScopedEmployeeIds(uid, role);
        var canManageDocs = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                            store.GetPermissionsForRole(role).Contains(PermissionKeys.DocumentManage, StringComparer.OrdinalIgnoreCase);
        if (meta.EmployeeId.HasValue)
        {
            if (scoped is not null && !scoped.Contains(meta.EmployeeId.Value))
            {
                return Forbid();
            }
        }
        else if (!canManageDocs && !string.Equals(meta.Category, "Policy", StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        var path = service.GetDocumentFullPath(meta);
        if (!System.IO.File.Exists(path)) return NotFound(new { message = "Stored file missing." });

        RecruitmentController.Audit(User, store, "document.downloaded", "Documents", "Document", id.ToString());
        return PhysicalFile(path, meta.ContentType, meta.OriginalFileName);
    }

    [HttpPatch("{id:int}/verify")]
    [HasPermission(PermissionKeys.DocumentManage)]
    public IActionResult Verify(int id, [FromQuery] bool isVerified = true)
    {
        var updated = service.VerifyDocument(id, isVerified);
        if (updated is null) return NotFound();
        RecruitmentController.Audit(User, store, "document.verified", "Documents", "Document", id.ToString(), new { isVerified });
        return Ok(updated);
    }
}

// === Phase 15: HR Analytics ===
[ApiController]
[Authorize]
[Route("api/analytics")]
public class AnalyticsController(PlatformModulesService service, HrDataStore store) : ControllerBase
{
    [HttpGet("overview")]
    [HasPermission(PermissionKeys.EmployeeViewAll)]
    public ActionResult<HrAnalyticsOverview> GetOverview()
    {
        var role = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        var includePayroll = string.Equals(role, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                             store.GetPermissionsForRole(role).Contains(PermissionKeys.PayrollView, StringComparer.OrdinalIgnoreCase);
        return Ok(service.GetAnalyticsOverview(includePayroll));
    }
}

