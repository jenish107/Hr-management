using System.Security.Claims;
using System.Text;
using HrManagement.Backend.Authorization;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class EmployeesController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    [HasPermission(PermissionKeys.EmployeeView)]
    public ActionResult<PagedEmployeesResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int? departmentId,
        [FromQuery] int? designationId,
        [FromQuery] EmployeeStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 200);

        var (userId, roleCode) = GetActor();
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        var canViewSalary = CanViewSalary(roleCode);
        var ownEmpId = GetOwnEmployeeId(userId);

        if (scopedIds is null && !designationId.HasValue)
        {
            var paged = store.GetEmployeesPaged(search, departmentId, status, safePage, safePageSize);
            foreach (var item in paged.Items)
            {
                store.EnrichEmployee(item);
                if (!canViewSalary) item.Salary = 0;
            }
            return Ok(paged);
        }

        var filtered = store.GetEmployees(search, departmentId, status)
            .Where(e => scopedIds is null || scopedIds.Contains(e.Id))
            .Where(e => !designationId.HasValue || e.DesignationId == designationId.Value)
            .ToList();

        var totalCount = filtered.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)safePageSize));
        var clampedPage = Math.Clamp(safePage, 1, totalPages);
        var items = filtered.Skip((clampedPage - 1) * safePageSize).Take(safePageSize).ToList();

        foreach (var item in items)
        {
            store.EnrichEmployee(item);
            if (!canViewSalary && item.Id != ownEmpId)
            {
                item.Salary = 0;
            }
        }

        return Ok(new PagedEmployeesResult
        {
            Items = items,
            TotalCount = totalCount,
            Page = clampedPage,
            PageSize = safePageSize,
            TotalPages = totalPages
        });
    }

    [HttpGet("export")]
    [HasPermission(PermissionKeys.EmployeeView)]
    public IActionResult ExportCsv(
        [FromQuery] string? search,
        [FromQuery] int? departmentId,
        [FromQuery] int? designationId,
        [FromQuery] EmployeeStatus? status)
    {
        var (userId, roleCode) = GetActor();
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        var canViewSalary = CanViewSalary(roleCode);

        var rows = store.GetEmployees(search, departmentId, status)
            .Where(e => scopedIds is null || scopedIds.Contains(e.Id))
            .Where(e => !designationId.HasValue || e.DesignationId == designationId.Value)
            .Select(e => store.EnrichEmployee(e)!)
            .ToList();

        var sb = new StringBuilder();
        var header = canViewSalary
            ? "EmployeeCode,FullName,Email,Phone,JobTitle,Designation,Department,Branch,Manager,TeamLeader,EmploymentType,Country,Currency,Salary,HireDate,Status"
            : "EmployeeCode,FullName,Email,Phone,JobTitle,Designation,Department,Branch,Manager,TeamLeader,EmploymentType,Country,HireDate,Status";
        sb.AppendLine(header);

        foreach (var e in rows)
        {
            var baseCols = new[]
            {
                e.EmployeeCode,
                e.FullName,
                e.Email,
                e.Phone,
                e.JobTitle,
                e.DesignationTitle ?? string.Empty,
                e.DepartmentName,
                e.Branch,
                e.ManagerName ?? string.Empty,
                e.TeamLeaderName ?? string.Empty,
                e.EmploymentType.ToString(),
                e.Country
            };

            var fields = canViewSalary
                ? baseCols.Concat([e.PayrollCurrency, e.Salary.ToString("0.00"), e.HireDate.ToString("yyyy-MM-dd"), e.Status.ToString()])
                : baseCols.Concat([e.HireDate.ToString("yyyy-MM-dd"), e.Status.ToString()]);

            sb.AppendLine(string.Join(",", fields.Select(CsvEscape)));
        }

        store.LogAudit(
            userId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            roleCode,
            "employee.exported_csv",
            "Employees",
            "Employee",
            null,
            null,
            new { count = rows.Count, includedSalary = canViewSalary },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        var bytes = Encoding.UTF8.GetBytes(sb.ToString());
        return File(bytes, "text/csv; charset=utf-8", $"employees-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    [HttpGet("{id:int}")]
    [HasPermission(PermissionKeys.EmployeeView)]
    public ActionResult<EmployeeViewModel> GetById(int id)
    {
        var (userId, roleCode) = GetActor();
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        if (scopedIds is not null && !scopedIds.Contains(id))
        {
            return Forbid();
        }

        var employee = store.GetEmployeeById(id);
        if (employee is null) return NotFound();

        if (!CanViewSalary(roleCode) && id != GetOwnEmployeeId(userId))
        {
            employee.Salary = 0;
        }

        return Ok(employee);
    }

    [HttpGet("{id:int}/history")]
    [HasPermission(PermissionKeys.EmployeeView)]
    public ActionResult<IEnumerable<EmployeeHistoryEntry>> GetHistory(int id)
    {
        var (userId, roleCode) = GetActor();
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        if (scopedIds is not null && !scopedIds.Contains(id))
        {
            return Forbid();
        }

        return Ok(store.GetEmployeeHistory(id));
    }

    [HttpPost("{id:int}/lifecycle")]
    [HasPermission(PermissionKeys.EmployeeUpdate)]
    public ActionResult<EmployeeViewModel> TransitionLifecycle(int id, [FromBody] EmployeeLifecycleRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (userId, roleCode) = GetActor();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";
        var (updated, error) = store.TransitionEmployeeLifecycle(id, request, userId, email);
        if (error is not null) return BadRequest(new { message = error });
        if (updated is null) return NotFound();

        store.LogAudit(
            userId,
            email,
            roleCode,
            $"employee.lifecycle.{request.Action.ToString().ToLowerInvariant()}",
            "Employees",
            "Employee",
            id.ToString(),
            null,
            new { updated.Status, request.EffectiveDate, request.Reason },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return Ok(updated);
    }

    [HttpPost]
    [HasPermission(PermissionKeys.EmployeeCreate)]
    public ActionResult<EmployeeViewModel> Create([FromBody] EmployeeRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (created, error) = store.CreateEmployee(request);
        if (error is not null) return BadRequest(new { message = error });

        var (userId, roleCode) = GetActor();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";
        store.RecordEmployeeHistory(
            created!.Id,
            "profile.created",
            $"Employee profile created for {created.FullName} ({created.EmployeeCode}).",
            userId,
            email,
            null,
            new { created.DepartmentId, created.DesignationId, created.ManagerId, Status = created.Status.ToString() });

        store.LogAudit(
            userId,
            email,
            roleCode,
            "employee.created",
            "Employees",
            "Employee",
            created.Id.ToString(),
            null,
            new { created.Id, created.EmployeeCode, created.Email, created.DepartmentId, created.JobTitle },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [HasPermission(PermissionKeys.EmployeeUpdate)]
    public ActionResult<EmployeeViewModel> Update(int id, [FromBody] EmployeeRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var before = store.GetEmployeeById(id);
        var (updated, error) = store.UpdateEmployee(id, request);
        if (error is not null) return BadRequest(new { message = error });
        if (updated is null) return NotFound();

        var (userId, roleCode) = GetActor();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";
        var summaryParts = new List<string>();
        if (before is not null)
        {
            if (before.DepartmentId != updated.DepartmentId) summaryParts.Add("department");
            if (before.DesignationId != updated.DesignationId) summaryParts.Add("designation");
            if (before.ManagerId != updated.ManagerId) summaryParts.Add("manager");
            if (before.TeamLeaderId != updated.TeamLeaderId) summaryParts.Add("team leader");
            if (before.Status != updated.Status) summaryParts.Add("status");
            if (before.Salary != updated.Salary) summaryParts.Add("salary");
        }

        store.RecordEmployeeHistory(
            updated.Id,
            "profile.updated",
            summaryParts.Count > 0 ? $"Updated {string.Join(", ", summaryParts)}." : "Updated employee profile details.",
            userId,
            email,
            before is null ? null : new { before.DepartmentId, before.DesignationId, before.ManagerId, before.TeamLeaderId, Status = before.Status.ToString() },
            new { updated.DepartmentId, updated.DesignationId, updated.ManagerId, updated.TeamLeaderId, Status = updated.Status.ToString() });

        store.LogAudit(
            userId,
            email,
            roleCode,
            "employee.updated",
            "Employees",
            "Employee",
            updated.Id.ToString(),
            before is null ? null : new { before.Email, before.DepartmentId, before.JobTitle, before.Salary, before.Status },
            new { updated.Email, updated.DepartmentId, updated.JobTitle, updated.Salary, updated.Status },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString());

        return Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [HasPermission(PermissionKeys.EmployeeArchive)]
    public IActionResult Delete(int id)
    {
        var archived = store.DeleteEmployee(id);
        if (!archived) return NotFound();

        var (userId, roleCode) = GetActor();
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "system";
        store.RecordEmployeeHistory(id, "profile.archived", "Employee archived (status set to Inactive).", userId, email);
        store.LogAudit(
            userId,
            email,
            roleCode,
            "employee.archived",
            "Employees",
            "Employee",
            id.ToString(),
            null,
            new { Status = nameof(EmployeeStatus.Inactive) },
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            "Employee soft-archived to preserve historical records.");

        return NoContent();
    }

    private (int UserId, string RoleCode) GetActor()
    {
        _ = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var roleCode = User.FindFirstValue(ClaimTypes.Role) ?? nameof(UserRole.Employee);
        return (userId, roleCode);
    }

    private bool CanViewSalary(string roleCode)
    {
        return string.Equals(roleCode, nameof(UserRole.SuperAdmin), StringComparison.OrdinalIgnoreCase) ||
               store.GetPermissionsForRole(roleCode).Contains(PermissionKeys.EmployeeSalaryView, StringComparer.OrdinalIgnoreCase);
    }

    private int? GetOwnEmployeeId(int userId)
    {
        var user = store.FindUserById(userId);
        if (user is null) return null;
        return user.EmployeeId ?? store.FindEmployeeByEmail(user.Email)?.Id;
    }

    private static string CsvEscape(string value)
    {
        if (value.Contains(',') || value.Contains('"') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }
        return value;
    }
}
