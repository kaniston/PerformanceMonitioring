using System.Globalization;
using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Services;

public interface IReportService
{
    Task<ReportPageViewModel> GetReportAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        ReportType reportType,
        string? machineId,
        string? shiftId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Builds the five Day 4 reports from the same range and loss services used by
/// analytics. The controller and CSV export consume this single filtered result.
/// </summary>
public sealed class ReportService : IReportService
{
    private readonly IOeeRangeService _rangeService;
    private readonly OeeCalculator _calculator;
    private readonly ILossAnalysisService _lossAnalysisService;
    private readonly IDemoTargetService _targetService;
    private readonly OeeSettings _oeeSettings;
    private readonly IMachineRepository _machineRepository;
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<ReportService> _logger;

    public ReportService(
        IOeeRangeService rangeService,
        OeeCalculator calculator,
        ILossAnalysisService lossAnalysisService,
        IDemoTargetService targetService,
        IOptions<OeeSettings> oeeSettings,
        IMachineRepository machineRepository,
        IShiftRepository shiftRepository,
        ILogger<ReportService> logger)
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

    public async Task<ReportPageViewModel> GetReportAsync(
        DateOnly? startDate,
        DateOnly? endDate,
        ReportType reportType,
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
        var targets = _targetService.GetTargets();

        var selectedMachineId = machines.FirstOrDefault(machine =>
            string.Equals(machine.Id, machineId, StringComparison.OrdinalIgnoreCase))?.Id ?? "";
        var selectedShiftId = shifts.FirstOrDefault(shift =>
            string.Equals(shift.Id, shiftId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(shift.ShiftName, shiftId, StringComparison.OrdinalIgnoreCase))?.Id ?? "";

        if (!DateRangeRules.TryNormalize(
                startDate,
                endDate,
                today,
                defaultWindowDays: 7,
                out var resolvedStart,
                out var resolvedEnd,
                out var error))
        {
            return new ReportPageViewModel
            {
                IsValid = false,
                ErrorMessage = error,
                ReportType = reportType,
                StartDate = resolvedStart,
                EndDate = resolvedEnd,
                MachineId = selectedMachineId,
                ShiftId = selectedShiftId,
                MachineOptions = machines,
                ShiftOptions = shifts,
                Targets = targets,
                GeneratedAt = DateTimeOffset.Now
            };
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
                return new ReportPageViewModel
                {
                    ReportType = reportType,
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
            var losses = _lossAnalysisService.Build(data, overall);

            return new ReportPageViewModel
            {
                ReportType = reportType,
                StartDate = resolvedStart,
                EndDate = resolvedEnd,
                MachineId = selectedMachineId,
                ShiftId = selectedShiftId,
                MachineOptions = machines,
                ShiftOptions = shifts,
                Targets = targets,
                Overall = overall,
                DailyRows = BuildDailyRows(data),
                MachineRows = BuildMachineRows(data, losses),
                ShiftRows = BuildShiftRows(data),
                DowntimeRows = BuildDowntimeRows(data),
                TargetComparison = TargetComparisonBuilder.Build(
                    overall,
                    targets,
                    _oeeSettings,
                    data.MachineShiftCount),
                LossAnalysis = losses,
                IncludesSampleData = data.IncludesSampleData,
                IncludesEnteredRecords = data.IncludesEnteredRecords,
                DataSourceNote = data.DataSourceNote,
                EvaluatedShiftDays = data.Periods.Count,
                GeneratedAt = DateTimeOffset.Now
            };
        }
        catch (ArgumentException exception)
        {
            _logger.LogWarning(exception, "Report range request was rejected.");
            return new ReportPageViewModel
            {
                IsValid = false,
                ErrorMessage = exception.Message,
                ReportType = reportType,
                StartDate = resolvedStart,
                EndDate = resolvedEnd,
                MachineId = selectedMachineId,
                ShiftId = selectedShiftId,
                MachineOptions = machines,
                ShiftOptions = shifts,
                Targets = targets,
                GeneratedAt = DateTimeOffset.Now
            };
        }
    }

    private static IReadOnlyList<ReportDailyRow> BuildDailyRows(OeeRangeData data)
    {
        var rows = new List<ReportDailyRow>();

        foreach (var period in data.Periods)
        {
            var machineLookup = period.Machines.ToDictionary(
                machine => machine.Id,
                StringComparer.OrdinalIgnoreCase);

            foreach (var (machineId, metrics) in period.MachineMetrics)
            {
                if (!machineLookup.TryGetValue(machineId, out var machine))
                {
                    continue;
                }

                rows.Add(new ReportDailyRow
                {
                    ProductionDate = period.ProductionDate,
                    Machine = machine,
                    Shift = period.Shift,
                    Metrics = metrics,
                    UsesEnteredRecords = period.UsesEnteredRecords
                });
            }
        }

        return rows
            .OrderBy(row => row.ProductionDate)
            .ThenBy(row => row.Shift.Id, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Machine.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private IReadOnlyList<ReportMachineRow> BuildMachineRows(
        OeeRangeData data,
        LossAnalysisViewModel losses)
    {
        return data.Machines
            .Select(machine =>
            {
                var metrics = data.Periods
                    .Where(period => period.MachineMetrics.ContainsKey(machine.Id))
                    .Select(period => period.MachineMetrics[machine.Id])
                    .ToList();
                if (metrics.Count == 0)
                {
                    return null;
                }

                var lossRow = losses.MachineRows.FirstOrDefault(row =>
                    string.Equals(row.Machine.Id, machine.Id, StringComparison.OrdinalIgnoreCase));
                var contributors = lossRow is null
                    ? "No quantified loss"
                    : string.Join(
                        " · ",
                        new[]
                            {
                                ("Availability", lossRow.AvailabilityMinutes),
                                ("Performance", lossRow.PerformanceMinutes),
                                ("Quality", lossRow.QualityMinutes)
                            }
                            .Where(entry => entry.Item2 > 0)
                            .OrderByDescending(entry => entry.Item2)
                            .Take(2)
                            .Select(entry => string.Create(
                                CultureInfo.InvariantCulture,
                                $"{entry.Item1} {entry.Item2:N0} min")));

                return new ReportMachineRow
                {
                    Machine = machine,
                    Metrics = _calculator.CalculateAggregate(metrics),
                    LossContributors = string.IsNullOrWhiteSpace(contributors)
                        ? "No quantified loss"
                        : contributors,
                    IncludesEnteredRecords = data.Periods.Any(period =>
                        period.UsesEnteredRecords && period.MachineMetrics.ContainsKey(machine.Id))
                };
            })
            .Where(row => row is not null)
            .Select(row => row!)
            .OrderByDescending(row => row.Metrics.OeePercent)
            .ThenBy(row => row.Machine.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private IReadOnlyList<ReportShiftRow> BuildShiftRows(OeeRangeData data)
    {
        return data.Periods
            .GroupBy(period => period.Shift.Id, StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(group => new ReportShiftRow
            {
                Shift = group.First().Shift,
                Metrics = _calculator.CalculateAggregate(
                    group.Select(period => period.OverallMetrics)),
                MachineCount = group
                    .SelectMany(period => period.MachineMetrics.Keys)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Count(),
                IncludesEnteredRecords = group.Any(period => period.UsesEnteredRecords)
            })
            .ToList();
    }

    private static IReadOnlyList<ReportDowntimeRow> BuildDowntimeRows(OeeRangeData data)
    {
        var rows = new List<ReportDowntimeRow>();

        foreach (var period in data.Periods)
        {
            var machineLookup = period.Machines.ToDictionary(
                machine => machine.Id,
                StringComparer.OrdinalIgnoreCase);

            foreach (var record in period.DowntimeRecords)
            {
                if (!machineLookup.TryGetValue(record.MachineId, out var machine))
                {
                    continue;
                }

                rows.Add(new ReportDowntimeRow
                {
                    ProductionDate = period.ProductionDate,
                    Shift = period.Shift,
                    Machine = machine,
                    Record = record,
                    UsesEnteredRecords = period.UsesEnteredRecords
                });
            }
        }

        return rows
            .OrderBy(row => row.ProductionDate)
            .ThenBy(row => row.Shift.Id, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Machine.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.Record.StartTime)
            .ToList();
    }
}
