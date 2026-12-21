using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class DashboardController(HrDataStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<DashboardSummary> GetSummary()
    {
        return Ok(store.GetDashboardSummary());
    }
}

