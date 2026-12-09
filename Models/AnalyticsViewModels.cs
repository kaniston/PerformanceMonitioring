using System.ComponentModel.DataAnnotations;

namespace PerformanceMonitoring.Models;

/// <summary>Time bucket used by the analytics trend chart.</summary>
public enum TrendGranularity
{
    Daily,
    Weekly,
    Monthly
}

/// <summary>One aggregated trend bucket. All values are server-calculated.</summary>
public sealed class OeeTrendPoint
{
    public required DateOnly PeriodStart { get; init; }
    public required DateOnly PeriodEnd { get; init; }
    public required string Label { get; init; }
    public required OeeMetrics Metrics { get; init; }

    public double OeePercent => Metrics.OeePercent;
    public double AvailabilityPercent => Metrics.AvailabilityPercent;
    public double PerformancePercent => Metrics.PerformancePercent;
    public double QualityPercent => Metrics.QualityPercent;
    public int TotalProductionCount => Metrics.TotalProductionCount;
    public int GoodProductionCount => Metrics.GoodProductionCount;
    public int RejectedProductionCount => Metrics.RejectedProductionCount;
    public int DowntimeMinutes => Metrics.DowntimeMinutes;
}

/// <summary>Machine comparison row produced from a date-range aggregate.</summary>
public sealed class MachineComparisonRow
{
    public required Machine Machine { get; init; }
    public required OeeMetrics Metrics { get; init; }
    public required PerformanceRating Rating { get; init; }
    public required string StatusLabel { get; init; }
}

/// <summary>Shift comparison row produced from a date-range aggregate.</summary>
public sealed class ShiftComparisonRow
{
    public required Shift Shift { get; init; }
    public required OeeMetrics Metrics { get; init; }
    public required PerformanceRating Rating { get; init; }
    public int MachineCount { get; init; }
}

/// <summary>Target-versus-actual line used by analytics and reports.</summary>
public sealed class TargetComparisonRow
{
    public required string MetricName { get; init; }
    public required double TargetValue { get; init; }
    public required double ActualValue { get; init; }
    public required string Unit { get; init; }
    public required int Decimals { get; init; }
    public required PerformanceRating Status { get; init; }
    public required string StatusLabel { get; init; }
    public required string Basis { get; init; }

    public double Difference => ActualValue - TargetValue;
    public double AchievementPercent => TargetValue > 0 ? ActualValue / TargetValue * 100d : 0d;
}

/// <summary>Production quantity analysis summary.</summary>
public sealed class ProductionAnalysisSummary
{
    public int TotalProductionCount { get; init; }
    public int GoodProductionCount { get; init; }
    public int RejectedProductionCount { get; init; }
    public double RejectionPercent { get; init; }
    public double AverageOeePercent { get; init; }
    public int TargetUnits { get; init; }
    public double AchievementPercent { get; init; }
    public int DifferenceUnits { get; init; }
    public required PerformanceRating Status { get; init; }
    public required string StatusLabel { get; init; }
    public int EvaluatedMachineShifts { get; init; }
    public required string TargetBasis { get; init; }
}

/// <summary>A single quantified loss line. Estimated lines are explicitly flagged.</summary>
public sealed class LossItem
{
    public required string CategoryKey { get; init; }
    public required string CategoryName { get; init; }
    public required string LossType { get; init; }
    public double Minutes { get; init; }
    public double ContributionPercent { get; init; }
    public double PlannedTimePercent { get; init; }
    public double? EstimatedQuantity { get; init; }
    public string QuantityUnit { get; init; } = "units";
    public bool IsEstimated { get; init; }
    public required string Source { get; init; }
    public required string Description { get; init; }
}

/// <summary>One of the three OEE loss categories.</summary>
public sealed class LossCategoryGroup
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public required IReadOnlyList<LossItem> Items { get; init; }
    public double TotalMinutes { get; init; }
    public double RecordedMinutes { get; init; }
    public double EstimatedMinutes { get; init; }
    public double ContributionPercent { get; init; }
    public double PlannedTimePercent { get; init; }

    public LossItem? LargestItem =>
        Items.Count > 0 ? Items.OrderByDescending(item => item.Minutes).First() : null;
}

/// <summary>Machine-wise loss breakdown for the loss analysis table.</summary>
public sealed class MachineLossRow
{
    public required Machine Machine { get; init; }
    public double AvailabilityMinutes { get; init; }
    public double PerformanceMinutes { get; init; }
    public double QualityMinutes { get; init; }
    public double TotalMinutes { get; init; }
    public required string TopContributor { get; init; }
}

/// <summary>Result of the OEE loss analysis module.</summary>
public sealed class LossAnalysisViewModel
{
    public required IReadOnlyList<LossCategoryGroup> Categories { get; init; }
    public required IReadOnlyList<MachineLossRow> MachineRows { get; init; }
    public LossCategoryGroup? LargestCategory { get; init; }
    public LossItem? LargestItem { get; init; }
    public double TotalLossMinutes { get; init; }
    public double RecordedLossMinutes { get; init; }
    public double EstimatedLossMinutes { get; init; }
    public required string MethodologyNote { get; init; }
}

/// <summary>Demonstration targets. They are editable in this session only.</summary>
public sealed class DemoTargets
{
    public double OeeTargetPercent { get; init; } = 85d;
    public double AvailabilityTargetPercent { get; init; } = 90d;
    public double PerformanceTargetPercent { get; init; } = 95d;
    public double QualityTargetPercent { get; init; } = 99d;

    /// <summary>Demo planning target for one machine in one shift.</summary>
    public int ProductionTargetUnitsPerMachineShift { get; init; } = 2800;

    public DateTimeOffset? LastUpdatedAt { get; init; }

    public static DemoTargets FromSettings(Configuration.OeeSettings settings) => new()
    {
        OeeTargetPercent = settings.TargetOeePercent,
        AvailabilityTargetPercent = settings.AvailabilityTargetPercent,
        PerformanceTargetPercent = settings.PerformanceTargetPercent,
        QualityTargetPercent = settings.QualityTargetPercent,
        ProductionTargetUnitsPerMachineShift = settings.ProductionTargetUnitsPerMachineShift
    };
}

/// <summary>Form payload for editing demonstration targets.</summary>
public sealed class DemoTargetUpdate
{
    [Range(0.01, 100, ErrorMessage = "OEE target must be between 0.01 and 100.")]
    public double OeeTargetPercent { get; set; } = 85d;

    [Range(0.01, 100, ErrorMessage = "Availability target must be between 0.01 and 100.")]
    public double AvailabilityTargetPercent { get; set; } = 90d;

    [Range(0.01, 100, ErrorMessage = "Performance target must be between 0.01 and 100.")]
    public double PerformanceTargetPercent { get; set; } = 95d;

    [Range(0.01, 100, ErrorMessage = "Quality target must be between 0.01 and 100.")]
    public double QualityTargetPercent { get; set; } = 99d;

    [Range(1, 1_000_000, ErrorMessage = "Production target must be a positive number of units.")]
    public int ProductionTargetUnitsPerMachineShift { get; set; } = 2800;
}

/// <summary>Everything needed to render the advanced analytics page.</summary>
public sealed class AnalyticsPageViewModel
{
    public bool IsValid { get; init; } = true;
    public string? ErrorMessage { get; init; }

    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public string MachineId { get; init; } = "";
    public string ShiftId { get; init; } = "";

    public required IReadOnlyList<Machine> MachineOptions { get; init; }
    public required IReadOnlyList<Shift> ShiftOptions { get; init; }
    public DemoTargets Targets { get; init; } = new();

    public OeeMetrics? Overall { get; init; }
    public IReadOnlyList<OeeTrendPoint> DailyTrend { get; init; } = [];
    public IReadOnlyList<OeeTrendPoint> WeeklyTrend { get; init; } = [];
    public IReadOnlyList<OeeTrendPoint> MonthlyTrend { get; init; } = [];
    public IReadOnlyList<MachineComparisonRow> MachineComparison { get; init; } = [];
    public IReadOnlyList<ShiftComparisonRow> ShiftComparison { get; init; } = [];
    public ProductionAnalysisSummary? Production { get; init; }
    public IReadOnlyList<TargetComparisonRow> TargetComparison { get; init; } = [];
    public LossAnalysisViewModel? LossAnalysis { get; init; }

    public bool IncludesSampleData { get; init; }
    public bool IncludesEnteredRecords { get; init; }
    public string DataSourceNote { get; init; } = "";
    public int EvaluatedShiftDays { get; init; }
    public int EvaluatedMachineShifts { get; init; }
    public DateTimeOffset GeneratedAt { get; init; } = DateTimeOffset.Now;

    public string MachineLabel =>
        string.IsNullOrWhiteSpace(MachineId)
            ? "All machines"
            : MachineOptions.FirstOrDefault(machine =>
                string.Equals(machine.Id, MachineId, StringComparison.OrdinalIgnoreCase))?.MachineName
              ?? "Selected machine";

    public string ShiftLabel =>
        string.IsNullOrWhiteSpace(ShiftId)
            ? "All shifts"
            : ShiftOptions.FirstOrDefault(shift =>
                string.Equals(shift.Id, ShiftId, StringComparison.OrdinalIgnoreCase))?.ShiftName
              ?? "Selected shift";
}

/// <summary>Compact shift comparison rendered directly on the dashboard.</summary>
public sealed class DashboardShiftComparison
{
    public required string ShiftName { get; init; }
    public required string Window { get; init; }
    public double OeePercent { get; init; }
    public double AvailabilityPercent { get; init; }
    public double PerformancePercent { get; init; }
    public double QualityPercent { get; init; }
    public int TotalProductionCount { get; init; }
    public int RejectedProductionCount { get; init; }
    public int DowntimeMinutes { get; init; }
    public required PerformanceRating Rating { get; init; }
}
