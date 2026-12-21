using HrManagement.Backend.Authorization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Authorize]
[Route("api/audit-logs")]
public class AuditLogsController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.AuditView)]
    public ActionResult<PagedAuditLogsResult> GetLogs(
        [FromQuery] string? module,
        [FromQuery] string? action,
        [FromQuery] int? actorUserId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30)
    {
        return Ok(store.GetAuditLogs(module, action, actorUserId, page, pageSize));
    }
}

