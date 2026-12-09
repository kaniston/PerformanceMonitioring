using Microsoft.AspNetCore.Mvc;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Controllers;

/// <summary>
/// Demonstration alert inbox. Evaluation and acknowledgement are explicit user
/// actions; there is no background monitor and no external notification channel.
/// </summary>
public class AlertsController : Controller
{
    private readonly IAlertService _alertService;
    private readonly ILogger<AlertsController> _logger;

    public AlertsController(IAlertService alertService, ILogger<AlertsController> logger)
    {
        _alertService = alertService;
        _logger = logger;
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(
        string? machineId,
        AlertSeverity? severity,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? acknowledged,
        string? shiftId,
        int page = 1,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var model = await _alertService.GetListAsync(
                machineId,
                severity,
                fromDate,
                toDate,
                acknowledged,
                shiftId,
                page,
                pageSize: 15,
                cancellationToken);
            return View(model);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to load the alert inbox.");

            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return View("Error", new ErrorViewModel
            {
                RequestId = HttpContext.TraceIdentifier,
                Message = "The alert inbox could not be loaded. Adjust the filters or try again."
            });
        }
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Details(string id, CancellationToken cancellationToken)
    {
        var model = await _alertService.GetDetailsAsync(id, cancellationToken);
        if (model is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("Error", new ErrorViewModel
            {
                RequestId = HttpContext.TraceIdentifier,
                Message = "The requested demonstration alert could not be found. It may have been lost when the application restarted."
            });
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Evaluate(
        DateOnly evaluationDate,
        string? evaluationShiftId,
        string? machineId,
        AlertSeverity? severity,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? acknowledged,
        string? shiftId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _alertService.EvaluateAsync(
                evaluationDate,
                evaluationShiftId,
                cancellationToken);

            TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
            _logger.LogInformation(
                "Alert evaluation for {EvaluationDate}, shift {ShiftId}: {Created} created, {Skipped} skipped.",
                evaluationDate,
                string.IsNullOrWhiteSpace(evaluationShiftId) ? "All shifts" : evaluationShiftId,
                result.CreatedCount,
                result.SkippedDuplicateCount);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            TempData["ErrorMessage"] = exception.Message;
        }

        return RedirectToAction(nameof(Index), new
        {
            machineId,
            severity,
            fromDate,
            toDate,
            acknowledged,
            shiftId
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Acknowledge(
        string id,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        var result = await _alertService.AcknowledgeAsync(id, cancellationToken);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;

        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl!)
            : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult UpdateRules(AlertRuleSet rules)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "The alert rule values could not be read. Check the numeric fields and try again.";
            return RedirectToAction(nameof(Index));
        }

        var result = _alertService.UpdateRules(rules);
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

        return RedirectToAction(nameof(Index));
    }
}
