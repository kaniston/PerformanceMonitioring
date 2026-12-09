namespace PerformanceMonitoring.Configuration;

/// <summary>
/// Thresholds and targets used to rate calculated OEE metrics.
/// Values are deliberately configurable so plant targets can be tuned later
/// without changing calculation code.
/// </summary>
public sealed class OeeSettings
{
    public const string SectionName = "OeeSettings";

    /// <summary>Company / plant OEE target.</summary>
    public double TargetOeePercent { get; set; } = 85.0;

    /// <summary>OEE at or above this value is rated "Attention"; below it is "Critical".</summary>
    public double WarningOeePercent { get; set; } = 70.0;

    public double AvailabilityTargetPercent { get; set; } = 90.0;
    public double AvailabilityWarningPercent { get; set; } = 85.0;

    public double PerformanceTargetPercent { get; set; } = 95.0;
    public double PerformanceWarningPercent { get; set; } = 90.0;

    public double QualityTargetPercent { get; set; } = 99.0;
    public double QualityWarningPercent { get; set; } = 97.0;

    /// <summary>
    /// Demonstration production-planning target for one machine in one shift.
    /// This is an editable example value, not an approved company target.
    /// </summary>
    public int ProductionTargetUnitsPerMachineShift { get; set; } = 2800;

    /// <summary>Scrap-rate limits (percentage of total production).</summary>
    public double ScrapWarningPercent { get; set; } = 2.0;
    public double ScrapCriticalPercent { get; set; } = 5.0;

    /// <summary>Downtime share of planned production time limits, in percent.</summary>
    public double DowntimeWarningPercent { get; set; } = 10.0;
    public double DowntimeCriticalPercent { get; set; } = 15.0;
}
