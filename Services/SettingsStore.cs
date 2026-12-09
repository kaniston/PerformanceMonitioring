using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Process-local settings store. Configuration supplies the starting values;
/// edits made on the Settings page last only for this application session, which
/// is consistent with the other demonstration stores in the application.
/// </summary>
public interface ISettingsStore
{
    DashboardSettings Dashboard { get; }
    OeeSettings Oee { get; }
    AlertSettings Alerts { get; }

    ServiceResult UpdateDashboard(DashboardSettings update);
    ServiceResult UpdateOee(OeeSettings update);
    ServiceResult UpdateAlerts(AlertSettings update);
    void Reset();
}

public sealed class SettingsStore : ISettingsStore
{
    private readonly object _sync = new();
    private readonly ILogger<SettingsStore> _logger;
    private readonly DashboardSettings _seedDashboard;
    private readonly OeeSettings _seedOee;
    private readonly AlertSettings _seedAlerts;

    private DashboardSettings _dashboard;
    private OeeSettings _oee;
    private AlertSettings _alerts;

    public SettingsStore(
        IOptions<DashboardSettings> dashboard,
        IOptions<OeeSettings> oee,
        IOptions<AlertSettings> alerts,
        ILogger<SettingsStore> logger)
    {
        _logger = logger;
        _seedDashboard = Clone(dashboard.Value);
        _seedOee = Clone(oee.Value);
        _seedAlerts = Clone(alerts.Value);
        _dashboard = Clone(_seedDashboard);
        _oee = Clone(_seedOee);
        _alerts = Clone(_seedAlerts);
    }

    public DashboardSettings Dashboard
    {
        get { lock (_sync) { return Clone(_dashboard); } }
    }

    public OeeSettings Oee
    {
        get { lock (_sync) { return Clone(_oee); } }
    }

    public AlertSettings Alerts
    {
        get { lock (_sync) { return Clone(_alerts); } }
    }

    public ServiceResult UpdateDashboard(DashboardSettings update)
    {
        if (string.IsNullOrWhiteSpace(update.PlantName))
        {
            return ServiceResult.Failure("Plant name is required.");
        }
        if (update.ShiftStartHour is < 0 or > 23)
        {
            return ServiceResult.Failure("Shift start hour must be between 0 and 23.");
        }
        if (update.ShiftDurationHours is < 1 or > 24)
        {
            return ServiceResult.Failure("Shift duration must be between 1 and 24 hours.");
        }

        lock (_sync)
        {
            _dashboard = Clone(update);
        }

        _logger.LogInformation("Updated session-only plant settings: {Plant}.", update.PlantName);
        return ServiceResult.Success("Plant settings updated for this session. Changes are not persisted to the database.");
    }

    public ServiceResult UpdateOee(OeeSettings update)
    {
        if (update.TargetOeePercent is <= 0 or > 100)
        {
            return ServiceResult.Failure("OEE target must be between 0 and 100%.");
        }
        if (update.WarningOeePercent < 0 || update.WarningOeePercent >= update.TargetOeePercent)
        {
            return ServiceResult.Failure("OEE warning threshold must be below the target.");
        }

        lock (_sync)
        {
            _oee = Clone(update);
        }

        _logger.LogInformation("Updated session-only OEE settings.");
        return ServiceResult.Success("OEE targets updated for this session. Changes are not persisted to the database.");
    }

    public ServiceResult UpdateAlerts(AlertSettings update)
    {
        lock (_sync)
        {
            _alerts = Clone(update);
        }

        _logger.LogInformation("Updated session-only alert settings.");
        return ServiceResult.Success("Alert settings updated for this session. Changes are not persisted to the database.");
    }

    public void Reset()
    {
        lock (_sync)
        {
            _dashboard = Clone(_seedDashboard);
            _oee = Clone(_seedOee);
            _alerts = Clone(_seedAlerts);
        }

        _logger.LogInformation("Reset session-only settings to their configuration defaults.");
    }

    private static DashboardSettings Clone(DashboardSettings source) => new()
    {
        PlantName = source.PlantName,
        PlantSubtitle = source.PlantSubtitle,
        ShiftName = source.ShiftName,
        ShiftStartHour = source.ShiftStartHour,
        ShiftDurationHours = source.ShiftDurationHours,
        DataSourceLabel = source.DataSourceLabel,
        IsSampleData = source.IsSampleData
    };

    private static OeeSettings Clone(OeeSettings source) => new()
    {
        TargetOeePercent = source.TargetOeePercent,
        WarningOeePercent = source.WarningOeePercent,
        AvailabilityTargetPercent = source.AvailabilityTargetPercent,
        AvailabilityWarningPercent = source.AvailabilityWarningPercent,
        PerformanceTargetPercent = source.PerformanceTargetPercent,
        PerformanceWarningPercent = source.PerformanceWarningPercent,
        QualityTargetPercent = source.QualityTargetPercent,
        QualityWarningPercent = source.QualityWarningPercent,
        ProductionTargetUnitsPerMachineShift = source.ProductionTargetUnitsPerMachineShift,
        ScrapWarningPercent = source.ScrapWarningPercent,
        ScrapCriticalPercent = source.ScrapCriticalPercent,
        DowntimeWarningPercent = source.DowntimeWarningPercent,
        DowntimeCriticalPercent = source.DowntimeCriticalPercent
    };

    private static AlertSettings Clone(AlertSettings source) => new()
    {
        AlertsEnabled = source.AlertsEnabled,
        OeeWarningPercent = source.OeeWarningPercent,
        OeeCriticalPercent = source.OeeCriticalPercent,
        AvailabilityWarningPercent = source.AvailabilityWarningPercent,
        AvailabilityCriticalPercent = source.AvailabilityCriticalPercent,
        PerformanceWarningPercent = source.PerformanceWarningPercent,
        PerformanceCriticalPercent = source.PerformanceCriticalPercent,
        QualityWarningPercent = source.QualityWarningPercent,
        QualityCriticalPercent = source.QualityCriticalPercent,
        DowntimeWarningMinutes = source.DowntimeWarningMinutes,
        DowntimeCriticalMinutes = source.DowntimeCriticalMinutes,
        RejectionWarningPercent = source.RejectionWarningPercent,
        RejectionCriticalPercent = source.RejectionCriticalPercent
    };
}
