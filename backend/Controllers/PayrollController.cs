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
[Route("api/payroll")]
public class PayrollController(PayrollService payrollService, HrDataStore store) : ControllerBase
{
    [HttpGet("rules")]
    [HasPermission(PermissionKeys.PayrollView)]
    public ActionResult<IEnumerable<PayrollRuleConfig>> GetRules() => Ok(payrollService.GetRules());

    [HttpPost("rules")]
    [HasPermission(PermissionKeys.PayrollManage)]
    public ActionResult<PayrollRuleConfig> CreateRule([FromBody] PayrollRuleConfig rule)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var created = payrollService.CreateRule(rule);
        Log("payroll.rule_created", "PayrollRule", created.Id.ToString(), new { created.Country, created.Currency, created.EffectiveDate });
        return Ok(created);
    }

    [HttpGet("exchange-rates")]
    [HasPermission(PermissionKeys.PayrollView)]
    public ActionResult<IEnumerable<ExchangeRateRecord>> GetRates() => Ok(payrollService.GetExchangeRates());

    [HttpPost("exchange-rates")]
    [HasPermission(PermissionKeys.PayrollManage)]
    public ActionResult<ExchangeRateRecord> CreateRate([FromBody] ExchangeRateRecord rate)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var created = payrollService.CreateExchangeRate(rate);
        Log("payroll.fx_rate_added", "ExchangeRate", created.Id.ToString(), new { created.FromCurrency, created.ToCurrency, created.Rate, created.Source });
        return Ok(created);
    }

    [HttpGet("salary-structures")]
    [HasPermission(PermissionKeys.PayrollView)]
    public ActionResult<IEnumerable<SalaryStructure>> GetStructures([FromQuery] int? employeeId) =>
        Ok(payrollService.GetSalaryStructures(employeeId));

    [HttpPost("salary-structures")]
    [HasPermission(PermissionKeys.PayrollManage)]
    public ActionResult<SalaryStructure> UpsertStructure([FromBody] SalaryStructure structure)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var created = payrollService.UpsertSalaryStructure(structure);
        Log("payroll.structure_updated", "SalaryStructure", created.Id.ToString(), new { created.EmployeeId, created.Currency, created.BaseSalaryMonthly });
        return Ok(created);
    }

    [HttpGet("runs")]
    [HasPermission(PermissionKeys.PayrollView)]
    public ActionResult<IEnumerable<PayrollRun>> GetRuns() => Ok(payrollService.GetRuns());

    [HttpGet("runs/{id:int}/items")]
    [HasPermission(PermissionKeys.PayrollView)]
    public ActionResult<IEnumerable<PayrollItem>> GetRunItems(int id) => Ok(payrollService.GetRunItems(id));

    [HttpPost("runs")]
    [HasPermission(PermissionKeys.PayrollManage)]
    public IActionResult GenerateRun([FromBody] GeneratePayrollRunRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (userId, _) = GetActor();
        var (run, error, statusCode) = payrollService.GeneratePayrollRun(request, userId);
        if (error is not null) return StatusCode(statusCode, new { message = error });

        Log("payroll.run_generated", "PayrollRun", run!.Id.ToString(), new { run.PeriodCode, run.ItemCount, run.TotalNetBaseCurrency });
        return Ok(run);
    }

    [HttpPatch("runs/{id:int}/review")]
    [HasPermission(PermissionKeys.PayrollApprove)]
    public IActionResult ReviewRun(int id, [FromBody] ReviewPayrollRunRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var (run, error, statusCode) = payrollService.ReviewRunAtomic(id, request);
        if (error is not null) return StatusCode(statusCode, new { message = error });
        if (run is null) return NotFound();

        Log($"payroll.run_{request.Status.ToString().ToLowerInvariant()}", "PayrollRun", run.Id.ToString(), new { run.Status, request.Comment });
        return Ok(run);
    }

    [HttpGet("my-payslips")]
    public ActionResult<IEnumerable<PayrollItem>> GetMyPayslips()
    {
        var (userId, _) = GetActor();
        var user = store.FindUserById(userId);
        var empId = user?.EmployeeId ?? (user is null ? null : store.FindEmployeeByEmail(user.Email)?.Id);
        if (!empId.HasValue) return Ok(Array.Empty<PayrollItem>());
        return Ok(payrollService.GetEmployeePayslips(empId.Value));
    }

    [HttpGet("items/{id:int}/payslip")]
    public IActionResult DownloadPayslip(int id)
    {
        var item = payrollService.GetItemById(id);
        if (item is null) return NotFound();

        var (userId, roleCode) = GetActor();
        var user = store.FindUserById(userId);
        var ownEmpId = user?.EmployeeId ?? (user is null ? null : store.FindEmployeeByEmail(user.Email)?.Id);
        var canViewAll = string.Equals(roleCode, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
                         store.GetPermissionsForRole(roleCode).Contains(PermissionKeys.PayrollView, StringComparer.OrdinalIgnoreCase);

        if (!canViewAll && item.EmployeeId != ownEmpId)
        {
            return Forbid();
        }

        var run = payrollService.GetRunById(item.PayrollRunId);
        var html = payrollService.RenderPayslipHtml(item, run);
        return Content(html, "text/html; charset=utf-8");
    }

    private (int UserId, string RoleCode) GetActor()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var roleCode = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        return (userId, roleCode);
    }

    private void Log(string action, string entityType, string entityId, object after)
    {
        var (userId, roleCode) = GetActor();
        store.LogAudit(userId, User.FindFirstValue(ClaimTypes.Email) ?? "system", roleCode,
            action, "Payroll", entityType, entityId, null, after,
            HttpContext.Connection.RemoteIpAddress?.ToString(), Request.Headers.UserAgent.ToString());
    }
}

