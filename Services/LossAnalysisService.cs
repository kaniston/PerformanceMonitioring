using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

public interface ILossAnalysisService
{
    LossAnalysisViewModel Build(OeeRangeData data, OeeMetrics overall);
}

/// <summary>
/// Classifies losses into the three OEE categories. Recorded downtime minutes are
/// kept distinct from estimated performance and rejected-unit time so the UI can
/// clearly label what was measured and what was inferred.
/// </summary>
public sealed class LossAnalysisService : ILossAnalysisService
{
    private const string AvailabilityKey = "availability";
    private const string PerformanceKey = "performance";
    private const string QualityKey = "quality";

    public LossAnalysisViewModel Build(OeeRangeData data, OeeMetrics overall)
    {
        var downtime = data.Periods
            .SelectMany(period => period.DowntimeRecords)
            .ToList();

        var availabilityItems = BuildAvailabilityItems(downtime, overall.PlannedProductionMinutes);
        var performanceItems = BuildPerformanceItems(data, overall.PlannedProductionMinutes);
        var qualityItems = BuildQualityItems(data, downtime, overall.PlannedProductionMinutes);

        var allItems = availabilityItems
            .Concat(performanceItems)
            .Concat(qualityItems)
            .OrderByDescending(item => item.Minutes)
            .ThenBy(item => item.LossType, StringComparer.Ordinal)
            .ToList();

        var totalLossMinutes = allItems.Sum(item => item.Minutes);
        var ratedItems = allItems
            .Select(item => new LossItem
            {
                CategoryKey = item.CategoryKey,
                CategoryName = item.CategoryName,
                LossType = item.LossType,
                Minutes = item.Minutes,
                ContributionPercent = totalLossMinutes > 0 ? item.Minutes / totalLossMinutes * 100d : 0d,
                PlannedTimePercent = item.PlannedTimePercent,
                EstimatedQuantity = item.EstimatedQuantity,
                QuantityUnit = item.QuantityUnit,
                IsEstimated = item.IsEstimated,
                Source = item.Source,
                Description = item.Description
            })
            .ToList();

        var categories = new List<LossCategoryGroup>
        {
            BuildCategory(AvailabilityKey, "Availability Losses", availabilityItems, totalLossMinutes, overall.PlannedProductionMinutes),
            BuildCategory(PerformanceKey, "Performance Losses", performanceItems, totalLossMinutes, overall.PlannedProductionMinutes),
            BuildCategory(QualityKey, "Quality Losses", qualityItems, totalLossMinutes, overall.PlannedProductionMinutes)
        };

        var largestItem = ratedItems.FirstOrDefault(item => item.Minutes > 0);
        var largestCategory = categories
            .OrderByDescending(category => category.TotalMinutes)
            .FirstOrDefault(category => category.TotalMinutes > 0);

        return new LossAnalysisViewModel
        {
            Categories = categories,
            MachineRows = BuildMachineRows(data),
            LargestCategory = largestCategory,
            LargestItem = largestItem,
            TotalLossMinutes = totalLossMinutes,
            RecordedLossMinutes = ratedItems.Where(item => !item.IsEstimated).Sum(item => item.Minutes),
            EstimatedLossMinutes = ratedItems.Where(item => item.IsEstimated).Sum(item => item.Minutes),
            MethodologyNote =
                "Availability and process-defect minutes come from recorded downtime events. Performance loss is estimated from the gap between actual and ideal speed, and rejected-unit time is estimated from rejected count × average ideal cycle time. Minor stops and rework are not separately captured by the current data model, so they are not claimed as measured."
        };
    }

    private static List<LossItem> BuildAvailabilityItems(
        IReadOnlyList<DowntimeRecord> downtime,
        int plannedProductionMinutes)
    {
        return downtime
            .Where(record => record.Category != DowntimeCategory.QualityIssues)
            .GroupBy(record => record.Category)
            .Select(group => CreateItem(
                AvailabilityKey,
                "Availability Losses",
                group.Key switch
                {
                    DowntimeCategory.MachineBreakdown => "Equipment Failure",
                    DowntimeCategory.Changeover => "Setup and Adjustment",
                    DowntimeCategory.MaterialShortage => "Material Shortage",
                    DowntimeCategory.PlannedMaintenance => "Planned Stoppage",
                    DowntimeCategory.OperatorStoppage => "Operator-Related Stoppage",
                    DowntimeCategory.OtherDowntime => "Other Unplanned Stoppage",
                    _ => group.Key.ToDisplayName()
                },
                group.Sum(record => record.DurationMinutes),
                plannedProductionMinutes,
                false,
                "Recorded downtime",
                $"Recorded {group.Key.ToDisplayName().ToLowerInvariant()} events. Duration is measured, not estimated.",
                null))
            .OrderByDescending(item => item.Minutes)
            .ThenBy(item => item.LossType, StringComparer.Ordinal)
            .ToList();
    }

    private static List<LossItem> BuildPerformanceItems(
        OeeRangeData data,
        int plannedProductionMinutes)
    {
        var estimatedMinutes = data.Periods
            .SelectMany(period => period.MachineMetrics.Values)
            .Sum(metrics => Math.Max(0d, 100d - metrics.PerformancePercent) / 100d * metrics.OperatingTimeMinutes);

        if (estimatedMinutes <= 0)
        {
            return [];
        }

        return
        [
            CreateItem(
                PerformanceKey,
                "Performance Losses",
                "Reduced Speed & Minor Stops",
                estimatedMinutes,
                plannedProductionMinutes,
                true,
                "Estimated from the performance gap",
                "Estimated time lost running below ideal cycle speed. Minor stops are not separately recorded, so they are included in this estimate rather than claimed as measured.",
                null)
        ];
    }

    private static List<LossItem> BuildQualityItems(
        OeeRangeData data,
        IReadOnlyList<DowntimeRecord> downtime,
        int plannedProductionMinutes)
    {
        var items = new List<LossItem>();

        var processDefectMinutes = downtime
            .Where(record => record.Category == DowntimeCategory.QualityIssues)
            .Sum(record => record.DurationMinutes);

        if (processDefectMinutes > 0)
        {
            items.Add(CreateItem(
                QualityKey,
                "Quality Losses",
                "Process Defects",
                processDefectMinutes,
                plannedProductionMinutes,
                false,
                "Recorded downtime",
                "Recorded downtime caused by quality issues and defect containment.",
                null));
        }

        var rejectedCount = data.Periods
            .SelectMany(period => period.MachineMetrics.Values)
            .Sum(metrics => metrics.RejectedProductionCount);

        if (rejectedCount > 0)
        {
            var rejectedMinutes = data.Periods
                .SelectMany(period => period.MachineMetrics.Values)
                .Sum(EstimateRejectedMinutes);

            items.Add(CreateItem(
                QualityKey,
                "Quality Losses",
                "Rejected Products",
                rejectedMinutes,
                plannedProductionMinutes,
                true,
                "Estimated from rejected count",
                "Estimated ideal production time represented by rejected units. The count is recorded; the time equivalent is calculated.",
                rejectedCount));
        }

        return items
            .OrderByDescending(item => item.Minutes)
            .ThenBy(item => item.LossType, StringComparer.Ordinal)
            .ToList();
    }

    private static LossCategoryGroup BuildCategory(
        string key,
        string name,
        IReadOnlyList<LossItem> rawItems,
        double totalLossMinutes,
        int plannedProductionMinutes)
    {
        var items = rawItems
            .Select(item => new LossItem
            {
                CategoryKey = item.CategoryKey,
                CategoryName = item.CategoryName,
                LossType = item.LossType,
                Minutes = item.Minutes,
                ContributionPercent = totalLossMinutes > 0 ? item.Minutes / totalLossMinutes * 100d : 0d,
                PlannedTimePercent = item.PlannedTimePercent,
                EstimatedQuantity = item.EstimatedQuantity,
                QuantityUnit = item.QuantityUnit,
                IsEstimated = item.IsEstimated,
                Source = item.Source,
                Description = item.Description
            })
            .ToList();

        var total = items.Sum(item => item.Minutes);
        return new LossCategoryGroup
        {
            Key = key,
            Name = name,
            Items = items,
            TotalMinutes = total,
            RecordedMinutes = items.Where(item => !item.IsEstimated).Sum(item => item.Minutes),
            EstimatedMinutes = items.Where(item => item.IsEstimated).Sum(item => item.Minutes),
            ContributionPercent = totalLossMinutes > 0 ? total / totalLossMinutes * 100d : 0d,
            PlannedTimePercent = plannedProductionMinutes > 0
                ? total / plannedProductionMinutes * 100d
                : 0d
        };
    }

    private static IReadOnlyList<MachineLossRow> BuildMachineRows(OeeRangeData data)
    {
        var machineIds = data.Periods
            .SelectMany(period => period.MachineMetrics.Keys)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var rows = new List<MachineLossRow>();

        foreach (var machineId in machineIds)
        {
            var machine = data.Machines.FirstOrDefault(candidate =>
                string.Equals(candidate.Id, machineId, StringComparison.OrdinalIgnoreCase));
            if (machine is null)
            {
                continue;
            }

            var periodMetrics = data.Periods
                .Where(period => period.MachineMetrics.ContainsKey(machineId))
                .Select(period => period.MachineMetrics[machineId])
                .ToList();
            if (periodMetrics.Count == 0)
            {
                continue;
            }

            var availabilityMinutes = data.Periods
                .SelectMany(period => period.DowntimeRecords)
                .Where(record =>
                    string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase) &&
                    record.Category != DowntimeCategory.QualityIssues)
                .Sum(record => (double)record.DurationMinutes);

            var performanceMinutes = periodMetrics
                .Sum(metrics => Math.Max(0d, 100d - metrics.PerformancePercent) / 100d * metrics.OperatingTimeMinutes);

            var qualityMinutes = data.Periods
                .SelectMany(period => period.DowntimeRecords)
                .Where(record =>
                    string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase) &&
                    record.Category == DowntimeCategory.QualityIssues)
                .Sum(record => (double)record.DurationMinutes)
                + periodMetrics.Sum(EstimateRejectedMinutes);

            var total = availabilityMinutes + performanceMinutes + qualityMinutes;
            var topContributor = new[]
                {
                    ("Availability", availabilityMinutes),
                    ("Performance", performanceMinutes),
                    ("Quality", qualityMinutes)
                }
                .OrderByDescending(entry => entry.Item2)
                .First()
                .Item1;

            rows.Add(new MachineLossRow
            {
                Machine = machine,
                AvailabilityMinutes = availabilityMinutes,
                PerformanceMinutes = performanceMinutes,
                QualityMinutes = qualityMinutes,
                TotalMinutes = total,
                TopContributor = topContributor
            });
        }

        return rows
            .OrderByDescending(row => row.TotalMinutes)
            .ThenBy(row => row.Machine.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static double EstimateRejectedMinutes(OeeMetrics metrics)
    {
        if (metrics.TotalProductionCount <= 0 || metrics.RejectedProductionCount <= 0)
        {
            return 0d;
        }

        var averageIdealCycleSeconds =
            metrics.TheoreticalProductionSeconds / metrics.TotalProductionCount;
        return metrics.RejectedProductionCount * averageIdealCycleSeconds / 60d;
    }

    private static LossItem CreateItem(
        string categoryKey,
        string categoryName,
        string lossType,
        double minutes,
        int plannedProductionMinutes,
        bool isEstimated,
        string source,
        string description,
        int? estimatedQuantity) => new()
    {
        CategoryKey = categoryKey,
        CategoryName = categoryName,
        LossType = lossType,
        Minutes = minutes,
        PlannedTimePercent = plannedProductionMinutes > 0
            ? minutes / plannedProductionMinutes * 100d
            : 0d,
        EstimatedQuantity = estimatedQuantity,
        QuantityUnit = "units",
        IsEstimated = isEstimated,
        Source = source,
        Description = description
    };
}
