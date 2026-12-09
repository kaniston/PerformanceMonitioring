namespace PerformanceMonitoring.Models;

/// <summary>Traffic-light rating used by cards, table rows and dashboard status.</summary>
public enum PerformanceRating
{
    Good,
    Warning,
    Critical,
    Information
}

public static class PerformanceRatingExtensions
{
    /// <summary>CSS modifier shared by badges, cards and chart-independent UI.</summary>
    public static string ToCssModifier(this PerformanceRating rating) => rating switch
    {
        PerformanceRating.Good => "good",
        PerformanceRating.Warning => "warning",
        PerformanceRating.Critical => "critical",
        _ => "info"
    };
}

/// <summary>High-level health message rendered in the dashboard header.</summary>
public sealed class DashboardStatus
{
    public required string Label { get; init; }
    public required string Detail { get; init; }
    public required PerformanceRating Rating { get; init; }
}

/// <summary>A machine together with its calculated shift metrics and rating.</summary>
public sealed class MachineMetrics
{
    public required Machine Machine { get; init; }
    public required OeeMetrics Metrics { get; init; }
    public required PerformanceRating Rating { get; init; }
    public required string StatusLabel { get; init; }
}

/// <summary>One aggregated hourly point for the production trend chart.</summary>
public sealed class HourlyProductionPoint
{
    public required DateTimeOffset HourStart { get; init; }
    public required string Label { get; init; }
    public int TotalCount { get; init; }
    public int GoodCount { get; init; }
    public int RejectedCount => TotalCount - GoodCount;
}

/// <summary>Calculated downtime distribution entry.</summary>
public sealed class DowntimeCategorySummary
{
    public required DowntimeCategory Category { get; init; }
    public int DurationMinutes { get; init; }

    /// <summary>Share of all recorded downtime (the doughnut chart total).</summary>
    public double ShareOfDowntimePercent { get; init; }

    /// <summary>Share of planned production time, used as supporting context.</summary>
    public double ShareOfPlannedTimePercent { get; init; }

    public string DisplayName => Category.ToDisplayName();
    public string CssKey => Category.ToCssKey();
}

/// <summary>
/// Display-ready KPI card data. Formatting is intentionally simple and driven
/// by Decimals/Unit so the Razor partial can keep it consistent everywhere.
/// </summary>
public sealed class KpiCard
{
    public required string Key { get; init; }
    public required string Label { get; init; }
    public required string IconName { get; init; }
    public required double Value { get; init; }
    public required int Decimals { get; init; }

    /// <summary>Display unit: "%", "units" or "min".</summary>
    public required string Unit { get; init; }

    public required string StatusText { get; init; }
    public required PerformanceRating Rating { get; init; }
    public required string SupportingText { get; init; }

    /// <summary>Optional 0-100 value used by the card's thin supporting bar.</summary>
    public double? ProgressPercent { get; init; }
}

/// <summary>
/// Everything required to render the Day 1 dashboard. All OEE values are
/// calculated by the backend service; the view performs formatting only.
/// </summary>
public sealed class DashboardViewModel
{
    public required string PlantName { get; init; }
    public required string ShiftName { get; init; }
    public required string ShiftWindow { get; init; }
    public required string DataSourceLabel { get; init; }
    public bool IsSampleData { get; init; }

    public required DateTimeOffset GeneratedAt { get; init; }
    public required OeeMetrics Overall { get; init; }
    public required DashboardStatus Status { get; init; }

    public double TargetOeePercent { get; init; }
    public double WarningOeePercent { get; init; }

    public required IReadOnlyList<MachineMetrics> Machines { get; init; }
    public required IReadOnlyList<HourlyProductionPoint> HourlyProduction { get; init; }
    public required IReadOnlyList<DowntimeCategorySummary> DowntimeCategories { get; init; }
    public required IReadOnlyList<KpiCard> PrimaryKpis { get; init; }
    public required IReadOnlyList<KpiCard> SecondaryKpis { get; init; }

    public required IReadOnlyList<ProductionLossSummary> ProductionLosses { get; init; }

    public int MachinesBelowTargetCount =>
        Machines.Count(machine => machine.Rating != PerformanceRating.Good);

    public DowntimeCategorySummary? TopDowntimeCategory =>
        DowntimeCategories.Count > 0 ? DowntimeCategories[0] : null;

    // Date filter properties
    public DateOnly ProductionDate { get; init; }
    public string AvailableDataPeriod { get; init; } = "";

    /// <summary>True when the dashboard is calculated from records entered in this session.</summary>
    public bool UsesEnteredRecords { get; init; }

    /// <summary>Most recent demonstration alerts held in this application session.</summary>
    public IReadOnlyList<ProductionAlert> RecentAlerts { get; init; } = [];

    /// <summary>Count of open (unacknowledged) demonstration alerts.</summary>
    public int UnacknowledgedAlertCount { get; init; }

    /// <summary>Seven-day daily OEE trend ending on the selected production date.</summary>
    public IReadOnlyList<OeeTrendPoint> OeeTrend { get; init; } = [];

    /// <summary>All-shift comparison for the selected production date.</summary>
    public IReadOnlyList<DashboardShiftComparison> ShiftComparisons { get; init; } = [];
}

/// <summary>
/// Machine details view model for the machine details page.
/// </summary>
public sealed class MachineDetailsViewModel
{
    public required string PlantName { get; init; }
    public required string DataSourceLabel { get; init; }
    public bool IsSampleData { get; init; }

    public required Machine Machine { get; init; }
    public required OeeMetrics Metrics { get; init; }
    public required PerformanceRating Rating { get; init; }
    public required string StatusLabel { get; init; }

    public required IReadOnlyList<DowntimeRecord> DowntimeRecords { get; init; }
    public required IReadOnlyList<DowntimeCategorySummary> DowntimeCategories { get; init; }
    public required IReadOnlyList<ProductionLossSummary> ProductionLosses { get; init; }

    public string ShiftName { get; init; } = "";
    public string ShiftWindow { get; init; } = "";
    public DateOnly ProductionDate { get; init; }
    public string AvailableDataPeriod { get; init; } = "";

    /// <summary>True when the details are calculated from records entered in this session.</summary>
    public bool UsesEnteredRecords { get; init; }
}

/// <summary>
/// Production loss summary for the three OEE loss categories.
/// </summary>
public sealed class ProductionLossSummary
{
    public required string Category { get; init; }
    public required string LossType { get; init; }
    public double LossMinutes { get; init; }
    public double LossPercent { get; init; }
    public required string Description { get; init; }
    public required string Source { get; init; }
}
