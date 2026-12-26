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
    public async Task<ActionResult<PagedAuditLogsResult>> GetLogs(
        [FromQuery] string? module,
        [FromQuery] string? action,
        [FromQuery] int? actorUserId,
        [FromQuery] DateTime? startDate,
        [FromQuery] DateTime? endDate,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30,
        CancellationToken cancellationToken = default)
    {
        if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
        {
            return BadRequest(new { message = "Start date cannot be later than end date." });
        }

        return Ok(await store.GetAuditLogsAsync(
            module,
            action,
            actorUserId,
            startDate,
            endDate,
            page,
            pageSize,
            cancellationToken));
    }
}

