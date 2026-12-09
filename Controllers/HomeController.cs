using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Controllers;

public class HomeController : Controller
{
    /// <summary>
    /// Small in-app overview of the Day 1 prototype. The dashboard itself is
    /// the application's default route.
    /// </summary>
    public IActionResult Index()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }
}
