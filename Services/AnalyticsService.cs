using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Services;

public interface IAnalyticsService
{
    Task<AnalyticsPageViewModel> GetAnalyticsAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        string? machineId,
        string? shiftId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Server-side advanced analytics. Every percentage is calculated by OeeCalculator
/// through the shared range service; the browser only renders supplied values.
/// </summary>
public sealed class AnalyticsService : IAnalyticsService
{
    private readonly IOeeRangeService _rangeService;
    private readonly OeeCalculator _calculator;
    private readonly ILossAnalysisService _lossAnalysisService;
    private readonly IDemoTargetService _targetService;
    private readonly OeeSettings _oeeSettings;
    private readonly IMachineRepository _machineRepository;
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<AnalyticsService> _logger;

    public AnalyticsService(
        IOeeRangeService rangeService,
        OeeCalculator calculator,
        ILossAnalysisService lossAnalysisService,
        IDemoTargetService targetService,
        IOptions<OeeSettings> oeeSettings,
        IMachineRepository machineRepository,
        IShiftRepository shiftRepository,
        ILogger<AnalyticsService> logger)
    {
        _rangeService = rangeService;
        _calculator = calculator;
        _lossAnalysisService = lossAnalysisService;
        _targetService = targetService;
        _oeeSettings = oeeSettings.Value;
        _machineRepository = machineRepository;
        _shiftRepository = shiftRepository;
        _logger = logger;
    }

    public async Task<AnalyticsPageViewModel> GetAnalyticsAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        string? machineId,
        string? shiftId,
        CancellationToken cancellationToken = default)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var machines = (await _machineRepository.GetAllAsync(cancellationToken))
            .OrderBy(machine => machine.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var shifts = (await _shiftRepository.GetAllAsync(cancellationToken))
            .Where(shift => shift.IsActive)
            .OrderBy(shift => shift.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var selectedMachineId = machines.FirstOrDefault(machine =>
            string.Equals(machine.Id, machineId, StringComparison.OrdinalIgnoreCase))?.Id ?? "";
        var selectedShiftId = shifts.FirstOrDefault(shift =>
            string.Equals(shift.Id, shiftId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(shift.ShiftName, shiftId, StringComparison.OrdinalIgnoreCase))?.Id ?? "";
        var targets = _targetService.GetTargets();

        if (!DateRangeRules.TryNormalize(
                startDate,
                endDate,
                today,
                defaultWindowDays: 30,
                out var resolvedStart,
                out var resolvedEnd,
                out var error))
        {
            return BuildErrorViewModel(
                resolvedStart,
                resolvedEnd,
                selectedMachineId,
                selectedShiftId,
                machines,
                shifts,
                targets,
                error!);
        }

        try
        {
            var data = await _rangeService.GetRangeAsync(
                resolvedStart,
                resolvedEnd,
                selectedMachineId,
                selectedShiftId,
                cancellationToken);

            if (data.Periods.Count == 0)
            {
                return new AnalyticsPageViewModel
                {
                    StartDate = resolvedStart,
                    EndDate = resolvedEnd,
                    MachineId = selectedMachineId,
                    ShiftId = selectedShiftId,
                    MachineOptions = machines,
                    ShiftOptions = shifts,
                    Targets = targets,
                    IncludesSampleData = data.IncludesSampleData,
                    IncludesEnteredRecords = data.IncludesEnteredRecords,
                    DataSourceNote = data.DataSourceNote,
                    GeneratedAt = DateTimeOffset.Now
                };
            }

            var overall = _calculator.CalculateAggregate(
                data.Periods.Select(period => period.OverallMetrics));

            var machineComparison = BuildMachineComparison(data, targets);
            var shiftComparison = BuildShiftComparison(data, targets);
            var targetComparison = TargetComparisonBuilder.Build(
                overall,
                targets,
                _oeeSettings,
                data.MachineShiftCount);
            var production = TargetComparisonBuilder.BuildProductionAnalysis(
                overall,
                targets,
                data.MachineShiftCount);
            var losses = _lossAnalysisService.Build(data, overall);

            return new AnalyticsPageViewModel
            {
                StartDate = resolvedStart,
                EndDate = resolvedEnd,
                MachineId = selectedMachineId,
                ShiftId = selectedShiftId,
                MachineOptions = machines,
                ShiftOptions = shifts,
                Targets = targets,
                Overall = overall,
                DailyTrend = OeeTrendBuilder.BuildDaily(data.Periods, _calculator),
                WeeklyTrend = OeeTrendBuilder.BuildWeekly(data.Periods, _calculator),
                MonthlyTrend = OeeTrendBuilder.BuildMonthly(data.Periods, _calculator),
                MachineComparison = machineComparison,
                ShiftComparison = shiftComparison,
                Production = production,
                TargetComparison = targetComparison,
                LossAnalysis = losses,
                IncludesSampleData = data.IncludesSampleData,
                IncludesEnteredRecords = data.IncludesEnteredRecords,
                DataSourceNote = data.DataSourceNote,
                EvaluatedShiftDays = data.Periods.Count,
                EvaluatedMachineShifts = data.MachineShiftCount,
                GeneratedAt = DateTimeOffset.Now
            };
        }
        catch (ArgumentException exception)
        {
            _logger.LogWarning(exception, "Analytics range request was rejected.");
            return BuildErrorViewModel(
                resolvedStart,
                resolvedEnd,
                selectedMachineId,
                selectedShiftId,
                machines,
                shifts,
                targets,
                exception.Message);
        }
    }

    private IReadOnlyList<MachineComparisonRow> BuildMachineComparison(
        OeeRangeData data,
        DemoTargets targets)
    {
        var rows = new List<MachineComparisonRow>();

        foreach (var machine in data.Machines)
        {
            var metrics = data.Periods
                .Where(period => period.MachineMetrics.ContainsKey(machine.Id))
                .Select(period => period.MachineMetrics[machine.Id])
                .ToList();
            if (metrics.Count == 0)
            {
                continue;
            }

            var aggregate = _calculator.CalculateAggregate(metrics);
            var rating = TargetComparisonBuilder.RateHigherIsBetter(
                aggregate.OeePercent,
                targets.OeeTargetPercent,
                _oeeSettings.WarningOeePercent);

            rows.Add(new MachineComparisonRow
            {
                Machine = machine,
                Metrics = aggregate,
                Rating = rating,
                StatusLabel = TargetComparisonBuilder.RatingLabel(rating)
            });
        }

        return rows
            .OrderByDescending(row => row.Metrics.OeePercent)
            .ThenBy(row => row.Machine.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private IReadOnlyList<ShiftComparisonRow> BuildShiftComparison(
        OeeRangeData data,
        DemoTargets targets)
    {
        return data.Periods
            .GroupBy(period => period.Shift.Id, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var metrics = _calculator.CalculateAggregate(
                    group.Select(period => period.OverallMetrics));
                var rating = TargetComparisonBuilder.RateHigherIsBetter(
                    metrics.OeePercent,
                    targets.OeeTargetPercent,
                    _oeeSettings.WarningOeePercent);

                return new ShiftComparisonRow
                {
                    Shift = group.First().Shift,
                    Metrics = metrics,
                    Rating = rating,
                    MachineCount = group
                        .SelectMany(period => period.MachineMetrics.Keys)
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .Count()
                };
            })
            .ToList();
    }

    private static AnalyticsPageViewModel BuildErrorViewModel(
        DateOnly start,
        DateOnly end,
        string machineId,
        string shiftId,
        IReadOnlyList<Machine> machines,
        IReadOnlyList<Shift> shifts,
        DemoTargets targets,
        string error) => new()
    {
        IsValid = false,
        ErrorMessage = error,
        StartDate = start,
        EndDate = end,
        MachineId = machineId,
        ShiftId = shiftId,
        MachineOptions = machines,
        ShiftOptions = shifts,
        Targets = targets,
        GeneratedAt = DateTimeOffset.Now
    };
}
