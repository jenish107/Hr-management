using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Authorize(Roles = nameof(UserRole.HR))]
[Route("api/[controller]")]
public class DepartmentsController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<IEnumerable<DepartmentViewModel>> GetAll()
    {
        return Ok(store.GetDepartments());
    }

    [HttpGet("{id:int}")]
    public ActionResult<DepartmentViewModel> GetById(int id)
    {
        var department = store.GetDepartmentById(id);
        return department is null ? NotFound() : Ok(department);
    }

    [HttpPost]
    public ActionResult<DepartmentViewModel> Create([FromBody] DepartmentRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var created = store.CreateDepartment(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public ActionResult<DepartmentViewModel> Update(int id, [FromBody] DepartmentRequest request)
    {
        if (!ModelState.IsValid) return ValidationProblem(ModelState);
        var updated = store.UpdateDepartment(id, request);
        return updated is null ? NotFound() : Ok(updated);
    }

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        var (deleted, error) = store.DeleteDepartment(id);
        if (error is not null) return Conflict(new { message = error });
        return deleted ? NoContent() : NotFound();
    }
}

