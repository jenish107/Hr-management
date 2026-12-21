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
    public ActionResult<PagedEmployeesResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int? departmentId,
        [FromQuery] EmployeeStatus? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var safePage = Math.Max(1, page);
        var safePageSize = Math.Clamp(pageSize, 1, 200);
        return Ok(store.GetEmployeesPaged(search, departmentId, status, safePage, safePageSize));
    }

    [HttpGet("{id:int}")]
    public ActionResult<EmployeeViewModel> GetById(int id)
    {
        var employee = store.GetEmployeeById(id);
        return employee is null ? NotFound() : Ok(employee);
    }

    [HttpPost]
    [Authorize(Roles = nameof(UserRole.HR))]
    public ActionResult<EmployeeViewModel> Create([FromBody] EmployeeRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (created, error) = store.CreateEmployee(request);
        if (error is not null) return BadRequest(new { message = error });

        return CreatedAtAction(nameof(GetById), new { id = created!.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = nameof(UserRole.HR))]
    public ActionResult<EmployeeViewModel> Update(int id, [FromBody] EmployeeRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);

        var (updated, error) = store.UpdateEmployee(id, request);
        if (error is not null) return BadRequest(new { message = error });

        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = nameof(UserRole.HR))]
    public IActionResult Delete(int id)
    {
        return store.DeleteEmployee(id) ? NoContent() : NotFound();
    }
}

