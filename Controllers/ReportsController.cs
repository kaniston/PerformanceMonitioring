using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Controllers;

/// <summary>
/// Filtered, print-friendly reports and CSV exports. The export is generated
/// from the same filtered report model that the page renders.
/// </summary>
public class ReportsController : Controller
{
    private readonly IReportService _reportService;
    private readonly IReportCsvService _csvService;
    private readonly ILogger<ReportsController> _logger;

    public ReportsController(
        IReportService reportService,
        IReportCsvService csvService,
        ILogger<ReportsController> logger)
    {
        _reportService = reportService;
        _csvService = csvService;
        _logger = logger;
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(
        DateOnly? startDate,
        DateOnly? endDate,
        ReportType reportType = ReportType.DailyProduction,
        string? machineId = null,
        string? shiftId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var model = await _reportService.GetReportAsync(
                startDate,
                endDate,
                reportType,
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
            _logger.LogError(exception, "Unable to build the requested report.");

            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return View("Error", new ErrorViewModel
            {
                RequestId = HttpContext.TraceIdentifier,
                Message = "The report could not be generated. Adjust the filters or try again."
            });
        }
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> ExportCsv(
        DateOnly? startDate,
        DateOnly? endDate,
        ReportType reportType = ReportType.DailyProduction,
        string? machineId = null,
        string? shiftId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var model = await _reportService.GetReportAsync(
                startDate,
                endDate,
                reportType,
                machineId,
                shiftId,
                cancellationToken);

            if (!model.IsValid)
            {
                TempData["ErrorMessage"] =
                    model.ErrorMessage ?? "The report filters are not valid; the export was not generated.";
                return RedirectToAction(nameof(Index), new
                {
                    startDate,
                    endDate,
                    reportType,
                    machineId,
                    shiftId
                });
            }

            var csv = _csvService.BuildCsv(model);
            var fileName = string.Create(
                CultureInfo.InvariantCulture,
                $"{reportType.ToCsvFileSlug()}-{model.StartDate:yyyyMMdd}-{model.EndDate:yyyyMMdd}.csv");

            _logger.LogInformation(
                "Exported {ReportType} report with {RowCount} data row(s) to {FileName}.",
                reportType,
                model.DataRowCount,
                fileName);

            return File(
                _csvService.ToUtf8Bytes(csv),
                "text/csv; charset=utf-8",
                fileName);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to export the requested report as CSV.");

            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return View("Error", new ErrorViewModel
            {
                RequestId = HttpContext.TraceIdentifier,
                Message = "The CSV export could not be generated. Return to reports and try again."
            });
        }
    }
}
