using System.Globalization;
using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Orchestrates sample data retrieval, validation, OEE calculation and
/// dashboard view-model construction. All business calculations stay on the
/// server; JavaScript only renders chart values supplied by this service.
/// </summary>
public sealed class OEEService : IOEEService
{
    private readonly ISampleDataProvider _dataProvider;
    private readonly OeeCalculator _calculator;
    private readonly OeeSettings _oeeSettings;
    private readonly DashboardSettings _dashboardSettings;
    private readonly OeeMetricsFactory _metricsFactory;
    private readonly IOeeRangeService? _rangeService;
    private readonly IAlertService? _alertService;
    private readonly IDemoTargetService? _targetService;
    private readonly ILogger<OEEService> _logger;

    public OEEService(
        ISampleDataProvider dataProvider,
        OeeCalculator calculator,
        IOptions<OeeSettings> oeeSettings,
        IOptions<DashboardSettings> dashboardSettings,
        ILogger<OEEService> logger,
        OeeMetricsFactory? metricsFactory = null,
        IOeeRangeService? rangeService = null,
        IAlertService? alertService = null,
        IDemoTargetService? targetService = null)
    {
        _dataProvider = dataProvider;
        _calculator = calculator;
        _oeeSettings = oeeSettings.Value;
        _dashboardSettings = dashboardSettings.Value;
        _metricsFactory = metricsFactory ?? new OeeMetricsFactory(calculator);
        _rangeService = rangeService;
        _alertService = alertService;
        _targetService = targetService;
        _logger = logger;
    }

    public async Task<DashboardViewModel> GetDashboardAsync(
        string? shiftName = null,
        DateOnly? productionDate = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var targets = GetTargets();

        // Apply shift filter
        var effectiveShiftName = ResolveShiftName(shiftName);
        var datasetShiftName = effectiveShiftName == "All shifts"
            ? _dashboardSettings.ShiftName
            : effectiveShiftName;
        var dataset = _dataProvider.GetSampleDataset(datasetShiftName, productionDate);
        ValidateDataset(dataset);

        var machines = dataset.Machines
            .Select(machine => BuildMachineMetrics(dataset, machine, targets))
            .ToList();

        var overall = _calculator.CalculateAggregate(machines.Select(machine => machine.Metrics));
        if (overall.WasPerformanceCapped)
        {
            _logger.LogWarning(
                "Aggregate performance exceeded 100% and was capped. Check production counts and ideal cycle times.");
        }

        var statusRating = RateHigherIsBetter(
            overall.OeePercent,
            targets.OeeTargetPercent,
            _oeeSettings.WarningOeePercent);

        var hourlyProduction = BuildHourlyProduction(dataset.ProductionRecords);
        var downtimeCategories = BuildDowntimeSummary(
            dataset.DowntimeRecords,
            overall.PlannedProductionMinutes);

        var productionLosses = BuildProductionLossSummary(
            overall,
            dataset.DowntimeRecords,
            overall.PlannedProductionMinutes);

        var (primaryKpis, secondaryKpis) = BuildKpiCards(
            overall,
            statusRating,
            machines,
            dataset,
            targets);

        var resolvedProductionDate = productionDate ?? DateOnly.FromDateTime(DateTime.Now);
        var oeeTrend = await BuildDashboardTrendAsync(
            resolvedProductionDate,
            effectiveShiftName,
            cancellationToken);
        var shiftComparisons = await BuildDashboardShiftComparisonsAsync(
            resolvedProductionDate,
            targets,
            cancellationToken);

        var dashboard = new DashboardViewModel
        {
            PlantName = _dashboardSettings.PlantName,
            ShiftName = effectiveShiftName,
            ShiftWindow =
                $"{dataset.ShiftStart:HH:mm} – {dataset.ShiftEnd:HH:mm}",
            DataSourceLabel = dataset.DataSourceLabel ?? _dashboardSettings.DataSourceLabel,
            IsSampleData = !dataset.UsesEnteredRecords && _dashboardSettings.IsSampleData,
            GeneratedAt = DateTimeOffset.Now,
            Overall = overall,
            Status = new DashboardStatus
            {
                Rating = statusRating,
                Label = GetDashboardStatusLabel(statusRating),
                Detail = BuildStatusDetail(
                    overall.OeePercent,
                    machines.Count,
                    machines.Count(machine => machine.Rating != PerformanceRating.Good),
                    targets.OeeTargetPercent)
            },
            TargetOeePercent = targets.OeeTargetPercent,
            WarningOeePercent = _oeeSettings.WarningOeePercent,
            Machines = machines,
            HourlyProduction = hourlyProduction,
            DowntimeCategories = downtimeCategories,
            PrimaryKpis = primaryKpis,
            SecondaryKpis = secondaryKpis,
            ProductionLosses = productionLosses,
            ProductionDate = resolvedProductionDate,
            AvailableDataPeriod = dataset.UsesEnteredRecords
                ? "Calculated only from production and downtime records entered in this application and stored in Neon PostgreSQL for the selected date and shift."
                : "Fictional sample records are replayed for the selected shift and production date.",
            UsesEnteredRecords = dataset.UsesEnteredRecords,
            OeeTrend = oeeTrend,
            ShiftComparisons = shiftComparisons,
            RecentAlerts = _alertService?.GetRecent(5) ?? [],
            UnacknowledgedAlertCount = _alertService?.CountUnacknowledged() ?? 0
        };

        return dashboard;
    }

    public Task<MachineDetailsViewModel> GetMachineDetailsAsync(
        string machineId,
        string? shiftName = null,
        DateOnly? productionDate = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var effectiveShiftName = ResolveShiftName(shiftName);
        var datasetShiftName = effectiveShiftName == "All shifts"
            ? _dashboardSettings.ShiftName
            : effectiveShiftName;
        var dataset = _dataProvider.GetSampleDataset(datasetShiftName, productionDate);
        ValidateDataset(dataset);

        var machine = dataset.Machines.FirstOrDefault(m => m.Id == machineId);
        if (machine == null)
        {
            throw new MachineNotFoundException(machineId);
        }

        var downtime = dataset.DowntimeRecords
            .Where(record => record.MachineId == machine.Id)
            .ToList();

        var metrics = _metricsFactory.Build(dataset, machine);
        var targets = GetTargets();

        var rating = RateHigherIsBetter(
            metrics.OeePercent,
            targets.OeeTargetPercent,
            _oeeSettings.WarningOeePercent);

        var statusLabel = rating switch
        {
            PerformanceRating.Good => "On target",
            PerformanceRating.Warning => "Attention",
            PerformanceRating.Critical => "Critical",
            _ => "Recorded"
        };

        var downtimeCategories = BuildDowntimeSummary(downtime, metrics.PlannedProductionMinutes);
        var productionLosses = BuildProductionLossSummary(metrics, downtime, metrics.PlannedProductionMinutes);

        var resolvedProductionDate = productionDate ?? DateOnly.FromDateTime(DateTime.Now);

        var viewModel = new MachineDetailsViewModel
        {
            PlantName = _dashboardSettings.PlantName,
            DataSourceLabel = dataset.DataSourceLabel ?? _dashboardSettings.DataSourceLabel,
            IsSampleData = !dataset.UsesEnteredRecords && _dashboardSettings.IsSampleData,
            Machine = machine,
            Metrics = metrics,
            Rating = rating,
            StatusLabel = statusLabel,
            DowntimeRecords = downtime,
            DowntimeCategories = downtimeCategories,
            ProductionLosses = productionLosses,
            ShiftName = effectiveShiftName,
            ShiftWindow = $"{dataset.ShiftStart:HH:mm} – {dataset.ShiftEnd:HH:mm}",
            ProductionDate = resolvedProductionDate,
            AvailableDataPeriod = dataset.UsesEnteredRecords
                ? "Calculated only from records entered in this application and stored in Neon PostgreSQL for the selected date and shift."
                : "Fictional sample records are replayed for the selected shift and production date.",
            UsesEnteredRecords = dataset.UsesEnteredRecords
        };

        return Task.FromResult(viewModel);
    }

    private MachineMetrics BuildMachineMetrics(
        SampleDataset dataset,
        Machine machine,
        DemoTargets targets)
    {
        var metrics = _metricsFactory.Build(dataset, machine);

        if (metrics.WasPerformanceCapped)
        {
            _logger.LogWarning(
                "Performance exceeded 100% for {MachineCode} and was capped. " +
                "Review its ideal cycle time and production records.",
                machine.Code);
        }

        var rating = RateHigherIsBetter(
            metrics.OeePercent,
            targets.OeeTargetPercent,
            _oeeSettings.WarningOeePercent);

        return new MachineMetrics
        {
            Machine = machine,
            Metrics = metrics,
            Rating = rating,
            StatusLabel = rating switch
            {
                PerformanceRating.Good => "On target",
                PerformanceRating.Warning => "Attention",
                PerformanceRating.Critical => "Critical",
                _ => "Recorded"
            }
        };
    }

    private string ResolveShiftName(string? requestedShiftName)
    {
        if (string.Equals(requestedShiftName, "All shifts", StringComparison.OrdinalIgnoreCase))
        {
            return "All shifts";
        }

        return _dashboardSettings.Shifts.GetShiftNames()
            .FirstOrDefault(name => string.Equals(name, requestedShiftName, StringComparison.OrdinalIgnoreCase))
            ?? _dashboardSettings.ShiftName;
    }

    /// <summary>
    /// Uses the editable session demonstration targets when available, otherwise
    /// falls back to configured settings for isolated unit tests.
    /// </summary>
    private DemoTargets GetTargets() =>
        _targetService?.GetTargets() ?? DemoTargets.FromSettings(_oeeSettings);

    /// <summary>
    /// Builds the last seven daily trend points ending on the selected date. The
    /// chart is supplementary; a failure here must not break the dashboard.
    /// </summary>
    private async Task<IReadOnlyList<OeeTrendPoint>> BuildDashboardTrendAsync(
        DateOnly productionDate,
        string effectiveShiftName,
        CancellationToken cancellationToken)
    {
        if (_rangeService is null)
        {
            return [];
        }

        try
        {
            var startDate = productionDate.AddDays(-6);
            var shiftId = ResolveShiftId(effectiveShiftName);
            var range = await _rangeService.GetRangeAsync(
                startDate,
                productionDate,
                machineId: null,
                shiftId: shiftId,
                cancellationToken);

            return OeeTrendBuilder.BuildDaily(range.Periods, _calculator);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            _logger.LogWarning(
                exception,
                "Dashboard trend could not be built for {ProductionDate}; rendering without it.",
                productionDate);
            return [];
        }
    }

    /// <summary>
    /// Compares all active shifts for the selected production date. Failure is
    /// contained so the primary dashboard calculations remain available.
    /// </summary>
    private async Task<IReadOnlyList<DashboardShiftComparison>> BuildDashboardShiftComparisonsAsync(
        DateOnly productionDate,
        DemoTargets targets,
        CancellationToken cancellationToken)
    {
        if (_rangeService is null)
        {
            return [];
        }

        try
        {
            var range = await _rangeService.GetRangeAsync(
                productionDate,
                productionDate,
                machineId: null,
                shiftId: null,
                cancellationToken);

            return range.Periods
                .GroupBy(period => period.Shift.Id, StringComparer.OrdinalIgnoreCase)
                .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group =>
                {
                    var shift = group.First().Shift;
                    var metrics = _calculator.CalculateAggregate(
                        group.Select(period => period.OverallMetrics));
                    var rating = RateHigherIsBetter(
                        metrics.OeePercent,
                        targets.OeeTargetPercent,
                        _oeeSettings.WarningOeePercent);

                    return new DashboardShiftComparison
                    {
                        ShiftName = shift.ShiftName,
                        Window = shift.Window,
                        OeePercent = metrics.OeePercent,
                        AvailabilityPercent = metrics.AvailabilityPercent,
                        PerformancePercent = metrics.PerformancePercent,
                        QualityPercent = metrics.QualityPercent,
                        TotalProductionCount = metrics.TotalProductionCount,
                        RejectedProductionCount = metrics.RejectedProductionCount,
                        DowntimeMinutes = metrics.DowntimeMinutes,
                        Rating = rating
                    };
                })
                .ToList();
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            _logger.LogWarning(
                exception,
                "Dashboard shift comparison could not be built for {ProductionDate}; rendering without it.",
                productionDate);
            return [];
        }
    }

    private static string? ResolveShiftId(string effectiveShiftName)
    {
        if (string.Equals(effectiveShiftName, "All shifts", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return effectiveShiftName switch
        {
            "Shift A" => "A",
            "Shift B" => "B",
            "Shift C" => "C",
            _ => null
        };
    }

    private (IReadOnlyList<KpiCard> Primary, IReadOnlyList<KpiCard> Secondary) BuildKpiCards(
        OeeMetrics overall,
        PerformanceRating overallRating,
        IReadOnlyList<MachineMetrics> machines,
        SampleDataset dataset,
        DemoTargets targets)
    {
        var availabilityRating = RateHigherIsBetter(
            overall.AvailabilityPercent,
            targets.AvailabilityTargetPercent,
            _oeeSettings.AvailabilityWarningPercent);

        var performanceRating = RateHigherIsBetter(
            overall.PerformancePercent,
            targets.PerformanceTargetPercent,
            _oeeSettings.PerformanceWarningPercent);

        var qualityRating = RateHigherIsBetter(
            overall.QualityPercent,
            targets.QualityTargetPercent,
            _oeeSettings.QualityWarningPercent);

        var downtimeRating = RateLowerIsBetter(
            overall.DowntimeSharePercent,
            _oeeSettings.DowntimeWarningPercent,
            _oeeSettings.DowntimeCriticalPercent);

        // Scrap rate is the inverse of quality and needs its own limits.
        var scrapRating = RateLowerIsBetter(
            overall.ScrapRatePercent,
            _oeeSettings.ScrapWarningPercent,
            _oeeSettings.ScrapCriticalPercent);

        var primary = new List<KpiCard>
        {
            new()
            {
                Key = "oee",
                Label = "Overall OEE",
                IconName = "gauge",
                Value = overall.OeePercent,
                Decimals = 2,
                Unit = "%",
                Rating = overallRating,
                StatusText = GetTargetStatusText(overallRating),
                SupportingText = BuildTargetSupport(
                    overall.OeePercent,
                    targets.OeeTargetPercent),
                ProgressPercent = ClampToPercent(overall.OeePercent)
            },
            new()
            {
                Key = "availability",
                Label = "Availability",
                IconName = "clock",
                Value = overall.AvailabilityPercent,
                Decimals = 1,
                Unit = "%",
                Rating = availabilityRating,
                StatusText = GetTargetStatusText(availabilityRating),
                SupportingText = BuildTargetSupport(
                    overall.AvailabilityPercent,
                    targets.AvailabilityTargetPercent),
                ProgressPercent = ClampToPercent(overall.AvailabilityPercent)
            },
            new()
            {
                Key = "performance",
                Label = "Performance",
                IconName = "bolt",
                Value = overall.PerformancePercent,
                Decimals = 1,
                Unit = "%",
                Rating = performanceRating,
                StatusText = GetTargetStatusText(performanceRating),
                SupportingText = BuildTargetSupport(
                    overall.PerformancePercent,
                    targets.PerformanceTargetPercent),
                ProgressPercent = ClampToPercent(overall.PerformancePercent)
            },
            new()
            {
                Key = "quality",
                Label = "Quality",
                IconName = "shield-check",
                Value = overall.QualityPercent,
                Decimals = 1,
                Unit = "%",
                Rating = qualityRating,
                StatusText = GetTargetStatusText(qualityRating),
                SupportingText = BuildTargetSupport(
                    overall.QualityPercent,
                    targets.QualityTargetPercent),
                ProgressPercent = ClampToPercent(overall.QualityPercent)
            }
        };

        var secondary = new List<KpiCard>
        {
            new()
            {
                Key = "total-production",
                Label = "Total Production",
                IconName = "cube",
                Value = overall.TotalProductionCount,
                Decimals = 0,
                Unit = "units",
                Rating = PerformanceRating.Information,
                StatusText = "Shift total",
                SupportingText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{machines.Count} assets · {(dataset.UsesEnteredRecords ? "entered records" : "sample shift")}")
            },
            new()
            {
                Key = "good-production",
                Label = "Good Production",
                IconName = "check-circle",
                Value = overall.GoodProductionCount,
                Decimals = 0,
                Unit = "units",
                Rating = qualityRating,
                StatusText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{overall.QualityPercent:0.0}% yield"),
                SupportingText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{overall.GoodProductionCount:N0} of {overall.TotalProductionCount:N0} units passed"),
                ProgressPercent = ClampToPercent(overall.QualityPercent)
            },
            new()
            {
                Key = "rejected-production",
                Label = "Rejected Production",
                IconName = "alert-triangle",
                Value = overall.RejectedProductionCount,
                Decimals = 0,
                Unit = "units",
                Rating = scrapRating,
                StatusText = GetScrapStatusText(scrapRating),
                SupportingText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{overall.ScrapRatePercent:0.00}% scrapped · {dataset.Machines.Count} assets")
            },
            new()
            {
                Key = "downtime",
                Label = "Total Downtime",
                IconName = "wrench",
                Value = overall.DowntimeMinutes,
                Decimals = 0,
                Unit = "min",
                Rating = downtimeRating,
                StatusText = GetDowntimeStatusText(downtimeRating),
                SupportingText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"{overall.DowntimeSharePercent:0.0}% of {overall.PlannedProductionMinutes:N0} planned min"),
                ProgressPercent = ClampToPercent(overall.DowntimeSharePercent)
            }
        };

        return (primary, secondary);
    }

    private static IReadOnlyList<HourlyProductionPoint> BuildHourlyProduction(
        IReadOnlyList<ProductionRecord> records)
    {
        return records
            .GroupBy(record =>
            {
                var value = record.RecordedAt;
                return new DateTimeOffset(
                    value.Year, value.Month, value.Day,
                    value.Hour, 0, 0, value.Offset);
            })
            .OrderBy(group => group.Key)
            .Select(group => new HourlyProductionPoint
            {
                HourStart = group.Key,
                Label = group.Key.ToString("HH:mm", CultureInfo.InvariantCulture),
                TotalCount = group.Sum(record => record.TotalCount),
                GoodCount = group.Sum(record => record.GoodCount)
            })
            .ToList();
    }

    private static IReadOnlyList<DowntimeCategorySummary> BuildDowntimeSummary(
        IReadOnlyList<DowntimeRecord> records,
        int plannedProductionMinutes)
    {
        var totalDowntime = records.Sum(record => record.DurationMinutes);
        if (totalDowntime <= 0 || plannedProductionMinutes <= 0)
        {
            return [];
        }

        return records
            .GroupBy(record => record.Category)
            .Select(group =>
            {
                var minutes = group.Sum(record => record.DurationMinutes);
                return new DowntimeCategorySummary
                {
                    Category = group.Key,
                    DurationMinutes = minutes,
                    ShareOfDowntimePercent = minutes / (double)totalDowntime * 100d,
                    ShareOfPlannedTimePercent = minutes / (double)plannedProductionMinutes * 100d
                };
            })
            .OrderByDescending(item => item.DurationMinutes)
            .ThenBy(item => item.DisplayName, StringComparer.Ordinal)
            .ToList();
    }

    private static IReadOnlyList<ProductionLossSummary> BuildProductionLossSummary(
        OeeMetrics overall,
        IReadOnlyList<DowntimeRecord> downtimeRecords,
        int plannedProductionMinutes)
    {
        var losses = new List<ProductionLossSummary>();

        // Availability losses (recorded downtime)
        var machineBreakdownMinutes = downtimeRecords
            .Where(r => r.Category == DowntimeCategory.MachineBreakdown)
            .Sum(r => r.DurationMinutes);
        var changeoverMinutes = downtimeRecords
            .Where(r => r.Category == DowntimeCategory.Changeover)
            .Sum(r => r.DurationMinutes);

        losses.Add(new ProductionLossSummary
        {
            Category = "Availability Losses",
            LossType = "Equipment Failure",
            LossMinutes = machineBreakdownMinutes,
            LossPercent = plannedProductionMinutes > 0 ? machineBreakdownMinutes / (double)plannedProductionMinutes * 100d : 0d,
            Description = "Recorded downtime from machine breakdowns and equipment failures.",
            Source = "Actual recorded downtime"
        });

        losses.Add(new ProductionLossSummary
        {
            Category = "Availability Losses",
            LossType = "Setup and Adjustment",
            LossMinutes = changeoverMinutes,
            LossPercent = plannedProductionMinutes > 0 ? changeoverMinutes / (double)plannedProductionMinutes * 100d : 0d,
            Description = "Recorded downtime from changeovers and setup adjustments.",
            Source = "Actual recorded downtime"
        });

        // Performance losses (estimated)
        // Minor stops = Material shortage + Operator stoppage + Other downtime
        var minorStopsMinutes = downtimeRecords
            .Where(r => r.Category == DowntimeCategory.MaterialShortage ||
                        r.Category == DowntimeCategory.OperatorStoppage ||
                        r.Category == DowntimeCategory.OtherDowntime)
            .Sum(r => r.DurationMinutes);

        // Reduced speed = estimated from performance loss (ideal vs actual speed)
        var reducedSpeedLossPercent = Math.Max(0, 100 - overall.PerformancePercent);
        var reducedSpeedMinutes = (int)(reducedSpeedLossPercent / 100d * overall.OperatingTimeMinutes);

        losses.Add(new ProductionLossSummary
        {
            Category = "Performance Losses",
            LossType = "Minor Stops",
            LossMinutes = minorStopsMinutes,
            LossPercent = plannedProductionMinutes > 0 ? minorStopsMinutes / (double)plannedProductionMinutes * 100d : 0d,
            Description = "Short stops from material shortages, operator issues, and miscellaneous stops.",
            Source = "Actual recorded downtime (minor stops)"
        });

        losses.Add(new ProductionLossSummary
        {
            Category = "Performance Losses",
            LossType = "Reduced Speed",
            LossMinutes = reducedSpeedMinutes,
            LossPercent = reducedSpeedLossPercent,
            Description = "Estimated production loss from running below ideal cycle rate.",
            Source = "Estimated from performance gap"
        });

        // Quality losses (estimated)
        // Process defects = Quality issues downtime + rejected units as time
        var qualityIssuesMinutes = downtimeRecords
            .Where(r => r.Category == DowntimeCategory.QualityIssues)
            .Sum(r => r.DurationMinutes);

        // Startup rejects = estimated from rejected production count * ideal cycle time
        var startupRejectsMinutes = (int)(overall.RejectedProductionCount * overall.OperatingTimeSeconds / (double)Math.Max(1, overall.TotalProductionCount) / 60d);

        losses.Add(new ProductionLossSummary
        {
            Category = "Quality Losses",
            LossType = "Process Defects",
            LossMinutes = qualityIssuesMinutes,
            LossPercent = plannedProductionMinutes > 0 ? qualityIssuesMinutes / (double)plannedProductionMinutes * 100d : 0d,
            Description = "Downtime from quality issues and defect containment.",
            Source = "Actual recorded downtime"
        });

        losses.Add(new ProductionLossSummary
        {
            Category = "Quality Losses",
            LossType = "Startup Rejects",
            LossMinutes = startupRejectsMinutes,
            LossPercent = overall.TotalProductionCount > 0 ? overall.RejectedProductionCount / (double)overall.TotalProductionCount * 100d : 0d,
            Description = "Estimated time lost to rejected units during startup and ramp-up.",
            Source = "Estimated from rejected count"
        });

        return losses;
    }

    private void ValidateDataset(SampleDataset dataset)
    {
        if (dataset.Machines.Count == 0)
        {
            throw new InvalidOperationException("The sample dataset contains no machines.");
        }

        if (dataset.ShiftEnd <= dataset.ShiftStart)
        {
            throw new InvalidOperationException("The sample shift end must be after its start.");
        }

        var machineIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var machine in dataset.Machines)
        {
            if (!machineIds.Add(machine.Id))
            {
                throw new InvalidOperationException($"Duplicate machine identifier '{machine.Id}'.");
            }

            if (machine.PlannedProductionMinutes <= 0)
            {
                throw new InvalidOperationException(
                    $"Machine '{machine.Code}' must have planned production time.");
            }

            if (machine.IdealCycleTimeSeconds <= 0)
            {
                throw new InvalidOperationException(
                    $"Machine '{machine.Code}' must have a positive ideal cycle time.");
            }
        }

        foreach (var record in dataset.ProductionRecords)
        {
            if (!machineIds.Contains(record.MachineId))
            {
                throw new InvalidOperationException(
                    $"Production record references unknown machine '{record.MachineId}'.");
            }

            if (record.TotalCount < 0 || record.GoodCount < 0 || record.GoodCount > record.TotalCount)
            {
                throw new InvalidOperationException(
                    $"Production record for '{record.MachineId}' has invalid quantities. " +
                    "Good count must be between zero and total count.");
            }

            if (dataset.UsesEnteredRecords)
            {
                if (record.PlannedProductionTimeMinutes is <= 0 or > 1440)
                {
                    throw new InvalidOperationException(
                        $"Production record for '{record.MachineId}' has invalid planned production time.");
                }

                if (record.OperatingTimeMinutes < 0 ||
                    record.OperatingTimeMinutes > record.PlannedProductionTimeMinutes)
                {
                    throw new InvalidOperationException(
                        $"Production record for '{record.MachineId}' has operating time outside the planned time.");
                }

                if (record.IdealCycleTimeSeconds <= 0)
                {
                    throw new InvalidOperationException(
                        $"Production record for '{record.MachineId}' has an invalid ideal cycle time.");
                }
            }
        }

        foreach (var record in dataset.DowntimeRecords)
        {
            if (!machineIds.Contains(record.MachineId))
            {
                throw new InvalidOperationException(
                    $"Downtime record references unknown machine '{record.MachineId}'.");
            }

            if (record.DurationMinutes <= 0)
            {
                throw new InvalidOperationException(
                    $"Downtime record for '{record.MachineId}' must have a positive duration.");
            }
        }
    }

    private PerformanceRating RateHigherIsBetter(double value, double target, double warningFloor)
    {
        if (value >= target)
        {
            return PerformanceRating.Good;
        }

        return value >= warningFloor
            ? PerformanceRating.Warning
            : PerformanceRating.Critical;
    }

    private static PerformanceRating RateLowerIsBetter(double value, double warningLimit, double criticalLimit)
    {
        if (value <= warningLimit)
        {
            return PerformanceRating.Good;
        }

        return value <= criticalLimit
            ? PerformanceRating.Warning
            : PerformanceRating.Critical;
    }

    private static string GetTargetStatusText(PerformanceRating rating) => rating switch
    {
        PerformanceRating.Good => "On target",
        PerformanceRating.Warning => "Below target",
        PerformanceRating.Critical => "Critical",
        _ => "Recorded"
    };

    private static string GetScrapStatusText(PerformanceRating rating) => rating switch
    {
        PerformanceRating.Good => "Within limit",
        PerformanceRating.Warning => "Elevated",
        PerformanceRating.Critical => "Critical",
        _ => "Recorded"
    };

    private static string GetDowntimeStatusText(PerformanceRating rating) => rating switch
    {
        PerformanceRating.Good => "Within limit",
        PerformanceRating.Warning => "Elevated",
        PerformanceRating.Critical => "Critical",
        _ => "Recorded"
    };

    private static string GetDashboardStatusLabel(PerformanceRating rating) => rating switch
    {
        PerformanceRating.Good => "On target",
        PerformanceRating.Warning => "Needs attention",
        PerformanceRating.Critical => "Critical condition",
        _ => "Monitoring"
    };

    private string BuildStatusDetail(
        double overallOee,
        int totalMachines,
        int machinesBelowTarget,
        double targetOeePercent)
    {
        var delta = overallOee - targetOeePercent;
        var comparison = Math.Abs(delta) < 0.05
            ? "at the OEE target"
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{Math.Abs(delta):0.0} pts {(delta > 0 ? "above" : "below")} the {targetOeePercent:0.#}% OEE target");

        var assetStatement = machinesBelowTarget == 0
            ? $"All {totalMachines} assets on target"
            : $"{machinesBelowTarget} of {totalMachines} assets below target";

        return $"{assetStatement} · {comparison}";
    }

    private static string BuildTargetSupport(double value, double target)
    {
        var delta = value - target;
        var comparison = Math.Abs(delta) < 0.05
            ? "at target"
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{Math.Abs(delta):0.0} pts {(delta > 0 ? "above" : "below")}");

        return string.Create(
            CultureInfo.InvariantCulture,
            $"Target {target:0.#}% · {comparison}");
    }

    private static double ClampToPercent(double value) =>
        Math.Clamp(value, 0d, 100d);
}
