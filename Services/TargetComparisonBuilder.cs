using System.Globalization;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Builds target-versus-actual rows and production achievement summaries from one
/// set of calculated metrics. Analytics and reports share this code so the
/// comparison rules cannot drift apart.
/// </summary>
public static class TargetComparisonBuilder
{
    public static IReadOnlyList<TargetComparisonRow> Build(
        OeeMetrics overall,
        DemoTargets targets,
        OeeSettings settings,
        int machineShiftCount)
    {
        return
        [
            CreatePercentTarget("OEE", overall.OeePercent, targets.OeeTargetPercent, settings.WarningOeePercent),
            CreatePercentTarget("Availability", overall.AvailabilityPercent, targets.AvailabilityTargetPercent, settings.AvailabilityWarningPercent),
            CreatePercentTarget("Performance", overall.PerformancePercent, targets.PerformanceTargetPercent, settings.PerformanceWarningPercent),
            CreatePercentTarget("Quality", overall.QualityPercent, targets.QualityTargetPercent, settings.QualityWarningPercent),
            CreateProductionTarget(overall, targets, machineShiftCount)
        ];
    }

    public static ProductionAnalysisSummary BuildProductionAnalysis(
        OeeMetrics overall,
        DemoTargets targets,
        int machineShiftCount)
    {
        var targetUnits = targets.ProductionTargetUnitsPerMachineShift * Math.Max(0, machineShiftCount);
        var achievement = targetUnits > 0
            ? overall.TotalProductionCount / (double)targetUnits * 100d
            : 0d;
        var status = achievement >= 100d
            ? PerformanceRating.Good
            : achievement >= 90d
                ? PerformanceRating.Warning
                : PerformanceRating.Critical;

        return new ProductionAnalysisSummary
        {
            TotalProductionCount = overall.TotalProductionCount,
            GoodProductionCount = overall.GoodProductionCount,
            RejectedProductionCount = overall.RejectedProductionCount,
            RejectionPercent = overall.ScrapRatePercent,
            AverageOeePercent = overall.OeePercent,
            TargetUnits = targetUnits,
            AchievementPercent = achievement,
            DifferenceUnits = overall.TotalProductionCount - targetUnits,
            Status = status,
            StatusLabel = status switch
            {
                PerformanceRating.Good => "Achieved",
                PerformanceRating.Warning => "Near target",
                _ => "Below target"
            },
            EvaluatedMachineShifts = machineShiftCount,
            TargetBasis = string.Create(
                CultureInfo.InvariantCulture,
                $"Demonstration target of {targets.ProductionTargetUnitsPerMachineShift:N0} units per machine-shift, scaled across {machineShiftCount:N0} evaluated machine-shift rows.")
        };
    }

    public static PerformanceRating RateHigherIsBetter(double value, double target, double warningFloor)
    {
        if (value >= target)
        {
            return PerformanceRating.Good;
        }

        return value >= warningFloor
            ? PerformanceRating.Warning
            : PerformanceRating.Critical;
    }

    public static string RatingLabel(PerformanceRating rating) => rating switch
    {
        PerformanceRating.Good => "On target",
        PerformanceRating.Warning => "Attention",
        _ => "Critical"
    };

    private static TargetComparisonRow CreatePercentTarget(
        string name,
        double actual,
        double target,
        double warning)
    {
        var status = RateHigherIsBetter(actual, target, warning);
        return new TargetComparisonRow
        {
            MetricName = name,
            TargetValue = target,
            ActualValue = actual,
            Unit = "%",
            Decimals = 2,
            Status = status,
            StatusLabel = status switch
            {
                PerformanceRating.Good => "Achieved",
                PerformanceRating.Warning => "Below target",
                _ => "Critical"
            },
            Basis = "Session demonstration target"
        };
    }

    private static TargetComparisonRow CreateProductionTarget(
        OeeMetrics overall,
        DemoTargets targets,
        int machineShiftCount)
    {
        var target = targets.ProductionTargetUnitsPerMachineShift * Math.Max(0, machineShiftCount);
        var achievement = target > 0 ? overall.TotalProductionCount / (double)target * 100d : 0d;
        var status = achievement >= 100d
            ? PerformanceRating.Good
            : achievement >= 90d
                ? PerformanceRating.Warning
                : PerformanceRating.Critical;

        return new TargetComparisonRow
        {
            MetricName = "Production",
            TargetValue = target,
            ActualValue = overall.TotalProductionCount,
            Unit = "units",
            Decimals = 0,
            Status = status,
            StatusLabel = status switch
            {
                PerformanceRating.Good => "Achieved",
                PerformanceRating.Warning => "Near target",
                _ => "Below target"
            },
            Basis = string.Create(
                CultureInfo.InvariantCulture,
                $"Demo target: {targets.ProductionTargetUnitsPerMachineShift:N0} units per machine-shift × {machineShiftCount:N0} evaluated rows")
        };
    }
}
