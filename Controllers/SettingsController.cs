using Microsoft.AspNetCore.Mvc;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Data.Neon;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;
using PerformanceMonitoring.Services.Interfaces;
using PerformanceMonitoring.Services.Neon;

namespace PerformanceMonitoring.Controllers;

/// <summary>
/// Settings management for the OEE Pulse application. Settings edited here are
/// held in memory for the current session only, consistent with the other
/// demonstration stores; they are not written to Neon PostgreSQL.
/// </summary>
public class SettingsController : Controller
{
    private readonly ISettingsStore _settingsStore;
    private readonly IDemoTargetService _targetService;
    private readonly IAlertService _alertService;
    private readonly NeonConnectionConfiguration _databaseConfiguration;
    private readonly NeonAuthConfiguration _authConfiguration;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<SettingsController> _logger;

    public SettingsController(
        ISettingsStore settingsStore,
        IDemoTargetService targetService,
        IAlertService alertService,
        NeonConnectionConfiguration databaseConfiguration,
        NeonAuthConfiguration authConfiguration,
        IWebHostEnvironment environment,
        ILogger<SettingsController> logger)
    {
        _settingsStore = settingsStore;
        _targetService = targetService;
        _alertService = alertService;
        _databaseConfiguration = databaseConfiguration;
        _authConfiguration = authConfiguration;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Index(string? section = null)
    {
        ViewData["Title"] = "Settings";
        ViewData["BreadcrumbTitle"] = "Settings";
        ViewData["ActiveNav"] = "settings";

        var model = BuildModel(section);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SavePlant(DashboardSettings update)
    {
        var result = _settingsStore.UpdateDashboard(update);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        if (!result.Succeeded && result.Errors.Count > 0)
        {
            TempData["ErrorMessage"] = result.Message + " " +
                string.Join(" ", result.Errors.SelectMany(e => e.Value));
        }

        return RedirectToAction(nameof(Index), new { section = "plant" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SaveOee(OeeSettings update)
    {
        var result = _settingsStore.UpdateOee(update);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;

        // Keep the session demonstration targets in sync with the OEE target edit.
        _targetService.UpdateTargets(new DemoTargetUpdate
        {
            OeeTargetPercent = update.TargetOeePercent,
            AvailabilityTargetPercent = update.AvailabilityTargetPercent,
            PerformanceTargetPercent = update.PerformanceTargetPercent,
            QualityTargetPercent = update.QualityTargetPercent,
            ProductionTargetUnitsPerMachineShift = update.ProductionTargetUnitsPerMachineShift
        });

        return RedirectToAction(nameof(Index), new { section = "oee" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SaveAlerts(AlertSettings update)
    {
        var result = _settingsStore.UpdateAlerts(update);
        TempData[result.Succeeded ? "SuccessMessage" : "ErrorMessage"] = result.Message;

        _alertService.UpdateRules(new AlertRuleSet
        {
            AlertsEnabled = update.AlertsEnabled,
            OeeWarningPercent = update.OeeWarningPercent,
            OeeCriticalPercent = update.OeeCriticalPercent,
            AvailabilityWarningPercent = update.AvailabilityWarningPercent,
            AvailabilityCriticalPercent = update.AvailabilityCriticalPercent,
            PerformanceWarningPercent = update.PerformanceWarningPercent,
            PerformanceCriticalPercent = update.PerformanceCriticalPercent,
            QualityWarningPercent = update.QualityWarningPercent,
            QualityCriticalPercent = update.QualityCriticalPercent,
            DowntimeWarningMinutes = update.DowntimeWarningMinutes,
            DowntimeCriticalMinutes = update.DowntimeCriticalMinutes,
            RejectionWarningPercent = update.RejectionWarningPercent,
            RejectionCriticalPercent = update.RejectionCriticalPercent
        });

        return RedirectToAction(nameof(Index), new { section = "alerts" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ResetSettings()
    {
        _settingsStore.Reset();
        TempData["SuccessMessage"] =
            "Settings reset to their configuration defaults for this session.";
        _logger.LogInformation("Settings reset to defaults by {User}.", User.Identity?.Name);
        return RedirectToAction(nameof(Index));
    }

    private SettingsPageViewModel BuildModel(string? section)
    {
        return new SettingsPageViewModel
        {
            ActiveSection = string.IsNullOrWhiteSpace(section) ? "plant" : section,
            Plant = _settingsStore.Dashboard,
            Oee = _settingsStore.Oee,
            Alerts = _settingsStore.Alerts,
            Targets = _targetService.GetTargets(),
            AlertRules = _alertService.GetRules(),
            SystemInfo = new SystemInfoViewModel
            {
                EnvironmentName = _environment.EnvironmentName,
                IsDevelopment = _environment.IsDevelopment(),
                DotNetVersion = Environment.Version.ToString(),
                DatabaseDescription = _databaseConfiguration.Describe(),
                DatabaseSource = _databaseConfiguration.Source,
                AuthBaseUrl = _authConfiguration.BaseUrl,
                CurrentUser = User.Identity?.Name ?? "Anonymous"
            }
        };
    }
}
