using System.Diagnostics;
using HrManagement.Backend.Data;
using HrManagement.Backend.Models;
using Microsoft.AspNetCore.Mvc;

namespace HrManagement.Backend.Controllers;

public class HomeController(HrDataStore store) : Controller
{
    public IActionResult Index()
    {
        var summary = store.GetDashboardSummary();
        return View(summary);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
