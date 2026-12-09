using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Controllers;

/// <summary>
/// Entry point for the OEE overview. The controller remains thin: it asks the
/// service for calculated metrics and handles unexpected data failures safely.
/// </summary>
public class DashboardController : Controller
{
    private readonly IOEEService _oeeService;
    private readonly IReportCsvService _csvService;
    private readonly ILogger<DashboardController> _logger;

    public DashboardController(
        IOEEService oeeService,
        IReportCsvService csvService,
        ILogger<DashboardController> logger)
    {
        _oeeService = oeeService;
        _csvService = csvService;
        _logger = logger;
    }

    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(string? shiftName, DateOnly? productionDate, CancellationToken cancellationToken)
    {
        try
        {
            var dashboard = await _oeeService.GetDashboardAsync(shiftName, productionDate, cancellationToken);
            return View(dashboard);
        }
        catch (OperationCanceledException)
        {
            // The browser cancelled the request; there is no response to render.
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to build the OEE performance dashboard.");

            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return View("Error", new ErrorViewModel
            {
                RequestId = HttpContext.TraceIdentifier,
                Message = "The dashboard data could not be loaded. Please return to the overview and try again."
            });
        }
    }

    [HttpGet]
    [Route("Dashboard/Details/{machineId}")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Details(string machineId, string? shiftName, DateOnly? productionDate, CancellationToken cancellationToken)
    {
        try
        {
            var details = await _oeeService.GetMachineDetailsAsync(machineId, shiftName, productionDate, cancellationToken);
            return View(details);
        }
        catch (OperationCanceledException)
        {
            // The browser cancelled the request; there is no response to render.
            throw;
        }
        catch (MachineNotFoundException exception)
        {
            _logger.LogWarning(exception, "Requested machine {MachineId} was not found.", machineId);

            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("Error", new ErrorViewModel
            {
                RequestId = HttpContext.TraceIdentifier,
                Message = "The requested machine could not be found in the selected dataset."
            });
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to build the machine details for {MachineId}", machineId);

            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return View("Error", new ErrorViewModel
            {
                RequestId = HttpContext.TraceIdentifier,
                Message = "The machine details could not be loaded. Please return to the overview and try again."
            });
        }
    }

    /// <summary>
    /// Exports the currently filtered machine metrics as a CSV file. The file is
    /// generated from the same server-calculated values shown on the dashboard.
    /// </summary>
    [HttpGet]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> ExportCsv(
        string? shiftName,
        DateOnly? productionDate,
        CancellationToken cancellationToken)
    {
        try
        {
            var dashboard = await _oeeService.GetDashboardAsync(shiftName, productionDate, cancellationToken);

            var csv = new StringBuilder();
            csv.AppendLine("Machine Code,Machine Name,Department,Production Line,Planned Production Time (min),Operating Time (min),Downtime (min),Total Production,Good Production,Rejected Production,Availability %,Performance %,Quality %,OEE %,Status");

            foreach (var machine in dashboard.Machines)
            {
                var metrics = machine.Metrics;
                csv.AppendLine(string.Join(',',
                    Csv(machine.Machine.MachineCode),
                    Csv(machine.Machine.MachineName),
                    Csv(machine.Machine.Department),
                    Csv(machine.Machine.ProductionLine),
                    Csv(metrics.PlannedProductionMinutes),
                    Csv(metrics.OperatingTimeMinutes),
                    Csv(metrics.DowntimeMinutes),
                    Csv(metrics.TotalProductionCount),
                    Csv(metrics.GoodProductionCount),
                    Csv(metrics.RejectedProductionCount),
                    Csv(metrics.AvailabilityPercent),
                    Csv(metrics.PerformancePercent),
                    Csv(metrics.QualityPercent),
                    Csv(metrics.OeePercent),
                    Csv(machine.StatusLabel)));
            }

            var shiftSlug = new string(
                (dashboard.ShiftName ?? "shift")
                    .Where(char.IsLetterOrDigit)
                    .ToArray())
                .ToLowerInvariant();
            var fileName = $"oee-{dashboard.ProductionDate:yyyyMMdd}-{shiftSlug}.csv";

            _logger.LogInformation(
                "Exported {MachineCount} machine metric row(s) to {FileName}.",
                dashboard.Machines.Count,
                fileName);

            return File(
                _csvService.ToUtf8Bytes(csv.ToString()),
                "text/csv; charset=utf-8",
                fileName);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Unable to export the OEE dashboard as CSV.");

            Response.StatusCode = StatusCodes.Status500InternalServerError;
            return View("Error", new ErrorViewModel
            {
                RequestId = HttpContext.TraceIdentifier,
                Message = "The CSV export could not be generated. Please return to the dashboard and try again."
            });
        }
    }

    /// <summary>
    /// Formats one cell for CSV. Text values go through the shared sanitiser so a
    /// machine name or department beginning with a spreadsheet control character
    /// cannot execute as a formula when the export is opened in Excel.
    /// </summary>
    private static string Csv(object? value)
    {
        return value switch
        {
            null => string.Empty,
            double number => number.ToString("0.##", CultureInfo.InvariantCulture),
            int integer => integer.ToString(CultureInfo.InvariantCulture),
            string text => ReportCsvService.TextCell(text),
            IFormattable formattable => ReportCsvService.TextCell(
                formattable.ToString(null, CultureInfo.InvariantCulture)),
            _ => ReportCsvService.TextCell(value.ToString())
        };
    }
}
