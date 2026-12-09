using Microsoft.AspNetCore.Mvc;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Controllers;

/// <summary>
/// Advanced analytics page. All aggregation is performed by the analytics
/// service; this controller only coordinates filters and demonstration target
/// edits held in memory for the current session.
/// </summary>
public class AnalyticsController : Controller
{
    private readonly IAnalyticsService _analyticsService;
    private readonly IDemoTargetService _targetService;
    private readonly ILogger<AnalyticsController> _logger;

    public AnalyticsController(
        IAnalyticsService analyticsService,
        IDemoTargetService targetService,
        ILogger<AnalyticsController> logger)
    {
        _analyticsService = analyticsService;
        _targetService = targetService;
        _logger = logger;
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(
        DateOnly? startDate,
        DateOnly? endDate,
        string? machineId,
        string? shiftId,
        CancellationToken cancellationToken)
    {
        try
        {
            var model = await _analyticsService.GetAnalyticsAsync(
                startDate,
                endDate,
                machineId,
                shiftId,
                cancellationToken);
            return View(model);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to build the analytics page.");

            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return View("Error", new ErrorViewModel
            {
                RequestId = HttpContext.TraceIdentifier,
                Message = "The advanced analytics could not be loaded. Adjust the filters or try again."
            });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult UpdateTargets(
        DemoTargetUpdate update,
        DateOnly? startDate,
        DateOnly? endDate,
        string? machineId,
        string? shiftId)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = string.Join(
                " ",
                ModelState.Values
                    .SelectMany(entry => entry.Errors)
                    .Select(error => error.ErrorMessage)
                    .Where(message => !string.IsNullOrWhiteSpace(message)));
            return RedirectToAction(nameof(Index), new { startDate, endDate, machineId, shiftId });
        }

        var result = _targetService.UpdateTargets(update);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;

        if (!result.Succeeded)
        {
            var details = string.Join(
                " ",
                result.Errors.SelectMany(entry => entry.Value).Distinct(StringComparer.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(details))
            {
                TempData["ErrorMessage"] = $"{result.Message} {details}";
            }
        }

        return RedirectToAction(nameof(Index), new { startDate, endDate, machineId, shiftId });
    }
}
