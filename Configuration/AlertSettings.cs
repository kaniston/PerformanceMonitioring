namespace PerformanceMonitoring.Configuration;

/// <summary>
/// Configurable demonstration alert thresholds. These are not official company
/// limits. The Alerts page can also edit a process-local copy for this session.
/// </summary>
public sealed class AlertSettings
{
    public const string SectionName = "AlertSettings";

    public bool AlertsEnabled { get; set; } = true;

    public double OeeWarningPercent { get; set; } = 70d;
    public double OeeCriticalPercent { get; set; } = 60d;

    public double AvailabilityWarningPercent { get; set; } = 85d;
    public double AvailabilityCriticalPercent { get; set; } = 75d;

    public double PerformanceWarningPercent { get; set; } = 90d;
    public double PerformanceCriticalPercent { get; set; } = 80d;

    public double QualityWarningPercent { get; set; } = 97d;
    public double QualityCriticalPercent { get; set; } = 95d;

    public int DowntimeWarningMinutes { get; set; } = 60;
    public int DowntimeCriticalMinutes { get; set; } = 120;

    public double RejectionWarningPercent { get; set; } = 3d;
    public double RejectionCriticalPercent { get; set; } = 5d;
}
