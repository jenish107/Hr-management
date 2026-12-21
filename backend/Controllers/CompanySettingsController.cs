using System.Security.Claims;
using HrManagement.Backend.Authorization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Authorize]
[Route("api/settings/company")]
public class CompanySettingsController(HrDataStore store) : ControllerBase
{
    [HttpGet("public")]
    public ActionResult<CompanyProfilePublicViewModel> GetPublicProfile()
    {
        var s = store.GetCompanySettings();
        return Ok(new CompanyProfilePublicViewModel
        {
            CompanyName = s.CompanyName,
            LogoUrl = s.LogoUrl,
            DefaultTimezone = s.DefaultTimezone,
            DefaultCurrency = s.DefaultCurrency,
            WorkingDays = s.WorkingDays,
            Attendance = s.Attendance
        });
    }

    [HttpGet]
    [HasPermission(PermissionKeys.SettingsView)]
    public ActionResult<CompanySettings> Get()
    {
        return Ok(store.GetCompanySettings());
    }

    [HttpPut]
    [HasPermission(PermissionKeys.SettingsManage)]
    public ActionResult<CompanySettings> Update([FromBody] CompanySettings request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actorId);
        var before = store.GetCompanySettings();
        var updated = store.UpdateCompanySettings(request, actorId);

        store.LogAudit(
            actorId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            User.FindFirstValue(ClaimTypes.Role) ?? "unknown",
            "settings.company_updated",
            "Settings",
            "CompanySettings",
            "1",
            before,
            updated,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            "Updated global company settings.");

        return Ok(updated);
    }
}

