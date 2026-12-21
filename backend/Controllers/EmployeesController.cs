using System.Security.Claims;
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
        [FromQuery] EmployeeStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 200);

        var (userId, roleCode) = GetActor();
        var scopedIds = store.GetScopedEmployeeIds(userId, roleCode);
        var canViewSalary = CanViewSalary(roleCode);

        if (scopedIds is null)
        {
            var paged = store.GetEmployeesPaged(search, departmentId, status, safePage, safePageSize);
            if (!canViewSalary) StripSalary(paged.Items);
            return Ok(paged);
        }

        // Scoped access for Employee / TeamLeader / Manager
        var scopedList = store.GetEmployees(search, departmentId, status)
            .Where(e => scopedIds.Contains(e.Id))
            .ToList();

        var totalCount = scopedList.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)safePageSize));
        var clampedPage = Math.Clamp(safePage, 1, totalPages);
        var items = scopedList.Skip((clampedPage - 1) * safePageSize).Take(safePageSize).ToList();

        if (!canViewSalary)
        {
            foreach (var item in items)
            {
                if (item.Id != GetOwnEmployeeId(userId) || !canViewSalary)
                {
                    item.Salary = 0;
                }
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

    [HttpPost]
    [HasPermission(PermissionKeys.EmployeeCreate)]
    public ActionResult<EmployeeViewModel> Create([FromBody] EmployeeRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (created, error) = store.CreateEmployee(request);
        if (error is not null) return BadRequest(new { message = error });

        var (userId, roleCode) = GetActor();
        store.LogAudit(
            userId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
            roleCode,
            "employee.created",
            "Employees",
            "Employee",
            created!.Id.ToString(),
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
        store.LogAudit(
            userId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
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
        store.LogAudit(
            userId,
            User.FindFirstValue(ClaimTypes.Email) ?? "system",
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

    private static void StripSalary(IEnumerable<EmployeeViewModel> employees)
    {
        foreach (var emp in employees)
        {
            emp.Salary = 0;
        }
    }
}
