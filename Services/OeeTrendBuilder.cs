using System.Globalization;
using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Aggregates server-calculated period metrics into daily, weekly and monthly
/// trend points. Buckets are calculated by summing time and count inputs through
/// OeeCalculator, never by averaging percentages.
/// </summary>
public static class OeeTrendBuilder
{
    public static IReadOnlyList<OeeTrendPoint> BuildDaily(
        IEnumerable<OeeRangePeriod> periods,
        OeeCalculator calculator)
    {
        return periods
            .GroupBy(period => period.ProductionDate)
            .OrderBy(group => group.Key)
            .Select(group => CreatePoint(
                group.Key,
                group.Key,
                group.Key.ToString("dd MMM", CultureInfo.InvariantCulture),
                group.Select(period => period.OverallMetrics),
                calculator))
            .ToList();
    }

    public static IReadOnlyList<OeeTrendPoint> BuildWeekly(
        IEnumerable<OeeRangePeriod> periods,
        OeeCalculator calculator)
    {
        return periods
            .GroupBy(period => GetWeekStart(period.ProductionDate))
            .OrderBy(group => group.Key)
            .Select(group => CreatePoint(
                group.Key,
                group.Key.AddDays(6),
                $"Week of {group.Key:dd MMM}",
                group.Select(period => period.OverallMetrics),
                calculator))
            .ToList();
    }

    public static IReadOnlyList<OeeTrendPoint> BuildMonthly(
        IEnumerable<OeeRangePeriod> periods,
        OeeCalculator calculator)
    {
        return periods
            .GroupBy(period => new DateOnly(period.ProductionDate.Year, period.ProductionDate.Month, 1))
            .OrderBy(group => group.Key)
            .Select(group => CreatePoint(
                group.Key,
                group.Key.AddMonths(1).AddDays(-1),
                group.Key.ToString("MMM yyyy", CultureInfo.InvariantCulture),
                group.Select(period => period.OverallMetrics),
                calculator))
            .ToList();
    }

    /// <summary>Monday-based week start used by weekly trend buckets.</summary>
    public static DateOnly GetWeekStart(DateOnly date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-offset);
    }

    private static OeeTrendPoint CreatePoint(
        DateOnly start,
        DateOnly end,
        string label,
        IEnumerable<OeeMetrics> metrics,
        OeeCalculator calculator)
    {
        return new OeeTrendPoint
        {
            PeriodStart = start,
            PeriodEnd = end,
            Label = label,
            Metrics = calculator.CalculateAggregate(metrics)
        };
    }
}
