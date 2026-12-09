namespace PerformanceMonitoring.Models;

/// <summary>
/// Immutable output of the OEE calculator. Values are expressed as percentages
/// on a 0-100 scale and reflect exactly one machine or a weighted aggregate.
/// </summary>
public sealed class OeeMetrics
{
    public int PlannedProductionMinutes { get; init; }
    public int DowntimeMinutes { get; init; }
    public int OperatingTimeMinutes { get; init; }
    public double OperatingTimeSeconds { get; init; }

    public int TotalProductionCount { get; init; }
    public int GoodProductionCount { get; init; }
    public int RejectedProductionCount { get; init; }

    /// <summary>Ideal seconds required to make every counted unit (ideal cycle time × count).</summary>
    public double TheoreticalProductionSeconds { get; init; }

    public double AvailabilityPercent { get; init; }
    public double PerformancePercent { get; init; }
    public double QualityPercent { get; init; }
    public double OeePercent { get; init; }

    /// <summary>Rejected units as a percentage of total production.</summary>
    public double ScrapRatePercent { get; init; }

    /// <summary>Downtime as a percentage of planned production time.</summary>
    public double DowntimeSharePercent { get; init; }

    /// <summary>
    /// True when reported output implied performance above 100%. The calculator
    /// caps performance at 100% to keep the score valid and surfaces this flag
    /// so data-quality problems can be logged rather than silently displayed.
    /// </summary>
    public bool WasPerformanceCapped { get; init; }
}
