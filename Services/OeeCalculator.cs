using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Pure OEE calculation component. It has no dependency on ASP.NET Core, the
/// database, configuration or the UI, which keeps the formulas independently
/// testable and reusable by future reporting jobs.
/// </summary>
public sealed class OeeCalculator
{
    /// <summary>
    /// Calculates OEE for one machine over a production period.
    ///
    /// Availability = Operating Time / Planned Production Time × 100
    /// Performance  = (Ideal Cycle Time × Total Count) / Operating Time × 100
    /// Quality      = Good Count / Total Count × 100
    /// OEE          = Availability × Performance × Quality / 10,000
    ///
    /// All time values are handled in a consistent unit before division:
    /// minutes are converted to seconds for the performance calculation.
    /// </summary>
    public OeeMetrics CalculateMachine(
        int plannedProductionMinutes,
        int downtimeMinutes,
        double idealCycleTimeSeconds,
        int totalProductionCount,
        int goodProductionCount)
    {
        if (plannedProductionMinutes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(plannedProductionMinutes),
                plannedProductionMinutes,
                "Planned production time must be greater than zero.");
        }

        if (downtimeMinutes < 0 || downtimeMinutes > plannedProductionMinutes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(downtimeMinutes),
                downtimeMinutes,
                "Downtime must be between zero and the planned production time.");
        }

        return CalculateMachineWithOperatingTime(
            plannedProductionMinutes,
            plannedProductionMinutes - downtimeMinutes,
            idealCycleTimeSeconds,
            totalProductionCount,
            goodProductionCount);
    }

    /// <summary>
    /// Calculates OEE when the production record carries an explicit operating time.
    /// This is used by Day 3 entered records; the Day 1/2 downtime-based overload
    /// delegates to the same formula so both paths stay consistent.
    /// </summary>
    public OeeMetrics CalculateMachineWithOperatingTime(
        int plannedProductionMinutes,
        int operatingTimeMinutes,
        double idealCycleTimeSeconds,
        int totalProductionCount,
        int goodProductionCount)
    {
        if (plannedProductionMinutes <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(plannedProductionMinutes),
                plannedProductionMinutes,
                "Planned production time must be greater than zero.");
        }

        if (operatingTimeMinutes < 0 || operatingTimeMinutes > plannedProductionMinutes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(operatingTimeMinutes),
                operatingTimeMinutes,
                "Operating time must be between zero and the planned production time.");
        }

        if (idealCycleTimeSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(idealCycleTimeSeconds),
                idealCycleTimeSeconds,
                "Ideal cycle time must be greater than zero.");
        }

        if (totalProductionCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(totalProductionCount),
                totalProductionCount,
                "Production count cannot be negative.");
        }

        if (goodProductionCount < 0 || goodProductionCount > totalProductionCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(goodProductionCount),
                goodProductionCount,
                "Good count must be between zero and the total production count.");
        }

        var downtimeMinutes = plannedProductionMinutes - operatingTimeMinutes;
        var operatingMinutes = operatingTimeMinutes;
        var operatingSeconds = operatingMinutes * 60d;
        var rejectedCount = totalProductionCount - goodProductionCount;

        // The availability denominator was validated above, so it cannot be zero.
        var availability = operatingMinutes / (double)plannedProductionMinutes * 100d;

        // Guard against division by zero when no production time is available.
        var rawPerformance = operatingSeconds > 0
            ? idealCycleTimeSeconds * totalProductionCount / operatingSeconds * 100d
            : 0d;

        // Invalid count / cycle-time combinations can imply >100% performance.
        // Cap the value, but keep a flag so the caller can report the data issue.
        var wasPerformanceCapped = rawPerformance > 100d;
        var performance = Math.Clamp(rawPerformance, 0d, 100d);

        // With no output there is no quality result to report, so quality is 0.
        var quality = totalProductionCount > 0
            ? goodProductionCount / (double)totalProductionCount * 100d
            : 0d;

        var oee = availability * performance * quality / 10000d;
        var theoreticalProductionSeconds = idealCycleTimeSeconds * totalProductionCount;
        var downtimeShare = downtimeMinutes / (double)plannedProductionMinutes * 100d;
        var scrapRate = totalProductionCount > 0
            ? rejectedCount / (double)totalProductionCount * 100d
            : 0d;

        return new OeeMetrics
        {
            PlannedProductionMinutes = plannedProductionMinutes,
            DowntimeMinutes = downtimeMinutes,
            OperatingTimeMinutes = operatingMinutes,
            OperatingTimeSeconds = operatingSeconds,
            TotalProductionCount = totalProductionCount,
            GoodProductionCount = goodProductionCount,
            RejectedProductionCount = rejectedCount,
            TheoreticalProductionSeconds = theoreticalProductionSeconds,
            AvailabilityPercent = availability,
            PerformancePercent = performance,
            QualityPercent = quality,
            OeePercent = oee,
            ScrapRatePercent = scrapRate,
            DowntimeSharePercent = downtimeShare,
            WasPerformanceCapped = wasPerformanceCapped
        };
    }

    /// <summary>
    /// Aggregates several assets using weighted time and count totals rather
    /// than averaging percentages. The OEE relationship is then recalculated
    /// from those aggregate inputs, which avoids Simpson's-paradox distortions.
    /// </summary>
    public OeeMetrics CalculateAggregate(IEnumerable<OeeMetrics> machineMetrics)
    {
        ArgumentNullException.ThrowIfNull(machineMetrics);

        var metrics = machineMetrics.ToList();
        if (metrics.Count == 0)
        {
            throw new ArgumentException("At least one machine metric is required.", nameof(machineMetrics));
        }

        var plannedMinutes = metrics.Sum(metric => metric.PlannedProductionMinutes);
        var downtimeMinutes = metrics.Sum(metric => metric.DowntimeMinutes);
        var operatingMinutes = plannedMinutes - downtimeMinutes;
        var operatingSeconds = operatingMinutes * 60d;
        var totalCount = metrics.Sum(metric => metric.TotalProductionCount);
        var goodCount = metrics.Sum(metric => metric.GoodProductionCount);
        var rejectedCount = totalCount - goodCount;
        var theoreticalSeconds = metrics.Sum(metric => metric.TheoreticalProductionSeconds);

        if (plannedMinutes <= 0)
        {
            throw new InvalidOperationException("Aggregate planned production time must be greater than zero.");
        }

        var availability = operatingMinutes / (double)plannedMinutes * 100d;
        var rawPerformance = operatingSeconds > 0
            ? theoreticalSeconds / operatingSeconds * 100d
            : 0d;

        var wasPerformanceCapped = metrics.Any(metric => metric.WasPerformanceCapped) ||
                                   rawPerformance > 100d;
        var performance = Math.Clamp(rawPerformance, 0d, 100d);
        var quality = totalCount > 0 ? goodCount / (double)totalCount * 100d : 0d;
        var oee = availability * performance * quality / 10000d;

        return new OeeMetrics
        {
            PlannedProductionMinutes = plannedMinutes,
            DowntimeMinutes = downtimeMinutes,
            OperatingTimeMinutes = operatingMinutes,
            OperatingTimeSeconds = operatingSeconds,
            TotalProductionCount = totalCount,
            GoodProductionCount = goodCount,
            RejectedProductionCount = rejectedCount,
            TheoreticalProductionSeconds = theoreticalSeconds,
            AvailabilityPercent = availability,
            PerformancePercent = performance,
            QualityPercent = quality,
            OeePercent = oee,
            ScrapRatePercent = totalCount > 0 ? rejectedCount / (double)totalCount * 100d : 0d,
            DowntimeSharePercent = downtimeMinutes / (double)plannedMinutes * 100d,
            WasPerformanceCapped = wasPerformanceCapped
        };
    }
}
