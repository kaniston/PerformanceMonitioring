using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Builds provider-agnostic date-range OEE data while preserving the Day 3 rule:
/// a date/shift pair uses entered production records when they exist, otherwise
/// it uses the deterministic sample dataset. Sample and entered records are never
/// mixed inside one date/shift calculation.
/// </summary>
public sealed class OeeRangeService : IOeeRangeService
{
    private readonly IMachineRepository _machineRepository;
    private readonly IShiftRepository _shiftRepository;
    private readonly IProductionRecordRepository _productionRepository;
    private readonly IDowntimeRecordRepository _downtimeRepository;
    private readonly SampleDataProvider _sampleDataProvider;
    private readonly OeeMetricsFactory _metricsFactory;
    private readonly OeeCalculator _calculator;
    private readonly ILogger<OeeRangeService> _logger;

    public OeeRangeService(
        IMachineRepository machineRepository,
        IShiftRepository shiftRepository,
        IProductionRecordRepository productionRepository,
        IDowntimeRecordRepository downtimeRepository,
        SampleDataProvider sampleDataProvider,
        OeeMetricsFactory metricsFactory,
        OeeCalculator calculator,
        ILogger<OeeRangeService> logger)
    {
        _machineRepository = machineRepository;
        _shiftRepository = shiftRepository;
        _productionRepository = productionRepository;
        _downtimeRepository = downtimeRepository;
        _sampleDataProvider = sampleDataProvider;
        _metricsFactory = metricsFactory;
        _calculator = calculator;
        _logger = logger;
    }

    public async Task<OeeRangeData> GetRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? machineId = null,
        string? shiftId = null,
        CancellationToken cancellationToken = default)
    {
        if (startDate > endDate)
        {
            throw new ArgumentException("Start date cannot be after end date.", nameof(startDate));
        }

        if (endDate.DayNumber - startDate.DayNumber + 1 > DateRangeRules.MaxRangeDays)
        {
            throw new ArgumentException(
                $"The date range cannot exceed {DateRangeRules.MaxRangeDays} days.",
                nameof(endDate));
        }

        cancellationToken.ThrowIfCancellationRequested();

        var machines = await _machineRepository.GetAllAsync(cancellationToken);
        var machineLookup = machines.ToDictionary(machine => machine.Id, StringComparer.OrdinalIgnoreCase);

        var allShifts = (await _shiftRepository.GetAllAsync(cancellationToken))
            .Where(shift => shift.IsActive)
            .OrderBy(shift => shift.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var selectedShifts = ResolveShifts(allShifts, shiftId);

        var resolvedShiftId = selectedShifts.Count == 1 ? selectedShifts[0].Id : null;
        var resolvedMachineId = string.IsNullOrWhiteSpace(machineId) ? null : machineId.Trim();

        // Entered-record existence is evaluated per date/shift across all machines,
        // so filtering to one machine does not accidentally switch the slice back
        // to sample data. The range methods apply the date and shift filters in the
        // repository instead of loading the full history.
        var enteredProduction = await _productionRepository.GetRangeAsync(
            startDate,
            endDate,
            resolvedShiftId,
            cancellationToken: cancellationToken);
        var enteredDowntime = await _downtimeRepository.GetRangeAsync(
            startDate,
            endDate,
            resolvedShiftId,
            cancellationToken: cancellationToken);

        var productionByKey = enteredProduction
            .GroupBy(record => PeriodKey(record.ProductionDate, record.ShiftId))
            .ToDictionary(group => group.Key, group => (IReadOnlyList<ProductionRecord>)group.ToList());
        var downtimeByKey = enteredDowntime
            .GroupBy(record => PeriodKey(record.ProductionDate, record.ShiftId))
            .ToDictionary(group => group.Key, group => (IReadOnlyList<DowntimeRecord>)group.ToList());

        var periods = new List<OeeRangePeriod>();

        for (var date = startDate; date <= endDate; date = date.AddDays(1))
        {
            foreach (var shift in selectedShifts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var key = PeriodKey(date, shift.Id);

                if (productionByKey.TryGetValue(key, out var periodProduction))
                {
                    var period = BuildEnteredPeriod(
                        date,
                        shift,
                        periodProduction,
                        downtimeByKey.GetValueOrDefault(key, []),
                        machineLookup,
                        resolvedMachineId);
                    if (period is not null)
                    {
                        periods.Add(period);
                    }

                    continue;
                }

                var samplePeriod = BuildSamplePeriod(date, shift, resolvedMachineId);
                if (samplePeriod is not null)
                {
                    periods.Add(samplePeriod);
                }
            }
        }

        var includedMachines = periods
            .SelectMany(period => period.Machines)
            .GroupBy(machine => machine.Id, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .OrderBy(machine => machine.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (includedMachines.Count == 0 && !string.IsNullOrWhiteSpace(resolvedMachineId))
        {
            includedMachines = machines
                .Where(machine => string.Equals(machine.Id, resolvedMachineId, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (includedMachines.Count == 0)
        {
            includedMachines = machines.ToList();
        }

        _logger.LogInformation(
            "Built OEE range {StartDate}..{EndDate}: {PeriodCount} date/shift slice(s), {EnteredCount} session slice(s), {SampleCount} sample slice(s).",
            startDate,
            endDate,
            periods.Count,
            periods.Count(period => period.UsesEnteredRecords),
            periods.Count(period => !period.UsesEnteredRecords));

        return new OeeRangeData
        {
            StartDate = startDate,
            EndDate = endDate,
            MachineId = resolvedMachineId,
            ShiftId = resolvedShiftId,
            Machines = includedMachines,
            Shifts = selectedShifts,
            Periods = periods,
            IncludesEnteredRecords = periods.Any(period => period.UsesEnteredRecords),
            IncludesSampleData = periods.Any(period => !period.UsesEnteredRecords),
            MachineShiftCount = periods.Sum(period => period.MachineMetrics.Count)
        };
    }

    private OeeRangePeriod? BuildEnteredPeriod(
        DateOnly date,
        Shift shift,
        IReadOnlyList<ProductionRecord> production,
        IReadOnlyList<DowntimeRecord> downtime,
        IReadOnlyDictionary<string, Machine> machineLookup,
        string? machineId)
    {
        var selectedProduction = string.IsNullOrWhiteSpace(machineId)
            ? production
            : production
                .Where(record => string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase))
                .ToList();

        if (selectedProduction.Count == 0)
        {
            return null;
        }

        var includedMachineIds = selectedProduction
            .Select(record => record.MachineId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var selectedDowntime = downtime
            .Where(record => includedMachineIds.Contains(record.MachineId))
            .ToList();

        var machineContexts = new List<Machine>();
        var metrics = new Dictionary<string, OeeMetrics>(StringComparer.OrdinalIgnoreCase);

        foreach (var group in selectedProduction.GroupBy(record => record.MachineId, StringComparer.OrdinalIgnoreCase))
        {
            var master = machineLookup.GetValueOrDefault(group.Key);
            var first = group.First();
            var planned = group.Sum(record => record.PlannedProductionTimeMinutes);
            var ideal = first.IdealCycleTimeSeconds > 0
                ? first.IdealCycleTimeSeconds
                : master?.IdealCycleTimeSeconds ?? 0;

            var machine = new Machine
            {
                Id = group.Key,
                MachineCode = master?.MachineCode ?? group.Key,
                MachineName = master?.MachineName ?? group.Key,
                Department = master?.Department ?? "",
                ProductionLine = master?.ProductionLine ?? "",
                MachineType = master?.MachineType ?? "Production",
                IsActive = master?.IsActive ?? true,
                CreatedAt = master?.CreatedAt ?? default,
                UpdatedAt = master?.UpdatedAt ?? default,
                PlannedProductionMinutes = planned > 0 ? planned : master?.PlannedProductionMinutes ?? 0,
                IdealCycleTimeSeconds = ideal
            };

            var machineProduction = group.ToList();
            var machineDowntime = selectedDowntime
                .Where(record => string.Equals(record.MachineId, group.Key, StringComparison.OrdinalIgnoreCase))
                .ToList();

            try
            {
                metrics[group.Key] = _metricsFactory.Build(machine, machineProduction, machineDowntime, true);
                machineContexts.Add(machine);
            }
            catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
            {
                _logger.LogWarning(
                    exception,
                    "Skipping invalid entered record set for {MachineCode} on {ProductionDate}, shift {ShiftId}.",
                    machine.MachineCode,
                    date,
                    shift.Id);
            }
        }

        if (metrics.Count == 0)
        {
            return null;
        }

        return new OeeRangePeriod
        {
            ProductionDate = date,
            Shift = shift,
            UsesEnteredRecords = true,
            Machines = machineContexts,
            ProductionRecords = selectedProduction,
            DowntimeRecords = selectedDowntime,
            MachineMetrics = metrics,
            OverallMetrics = _calculator.CalculateAggregate(metrics.Values)
        };
    }

    private OeeRangePeriod? BuildSamplePeriod(DateOnly date, Shift shift, string? machineId)
    {
        var sample = _sampleDataProvider.GetSampleDataset(shift.ShiftName, date);
        var selectedMachines = string.IsNullOrWhiteSpace(machineId)
            ? sample.Machines
            : sample.Machines
                .Where(machine => string.Equals(machine.Id, machineId, StringComparison.OrdinalIgnoreCase))
                .ToList();

        if (selectedMachines.Count == 0)
        {
            return null;
        }

        var includedIds = selectedMachines
            .Select(machine => machine.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var production = sample.ProductionRecords
            .Where(record => includedIds.Contains(record.MachineId))
            .ToList();
        var downtime = sample.DowntimeRecords
            .Where(record => includedIds.Contains(record.MachineId))
            .Select(record => NormalizeSampleDowntime(record, date, shift))
            .ToList();

        var metrics = new Dictionary<string, OeeMetrics>(StringComparer.OrdinalIgnoreCase);
        foreach (var machine in selectedMachines)
        {
            var machineProduction = production
                .Where(record => string.Equals(record.MachineId, machine.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var machineDowntime = downtime
                .Where(record => string.Equals(record.MachineId, machine.Id, StringComparison.OrdinalIgnoreCase))
                .ToList();
            metrics[machine.Id] = _metricsFactory.Build(machine, machineProduction, machineDowntime, false);
        }

        return new OeeRangePeriod
        {
            ProductionDate = date,
            Shift = shift,
            UsesEnteredRecords = false,
            Machines = selectedMachines,
            ProductionRecords = production,
            DowntimeRecords = downtime,
            MachineMetrics = metrics,
            OverallMetrics = _calculator.CalculateAggregate(metrics.Values)
        };
    }

    private static IReadOnlyList<Shift> ResolveShifts(IReadOnlyList<Shift> shifts, string? shiftId)
    {
        if (string.IsNullOrWhiteSpace(shiftId) ||
            string.Equals(shiftId, "all", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(shiftId, "All shifts", StringComparison.OrdinalIgnoreCase))
        {
            return shifts;
        }

        var selected = shifts
            .Where(shift =>
                string.Equals(shift.Id, shiftId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(shift.ShiftName, shiftId, StringComparison.OrdinalIgnoreCase))
            .ToList();

        return selected.Count > 0 ? selected : shifts;
    }

    private static DowntimeRecord NormalizeSampleDowntime(
        DowntimeRecord record,
        DateOnly productionDate,
        Shift shift)
    {
        var start = TimeOnly.FromDateTime(record.OccurredAt.DateTime);
        return new DowntimeRecord
        {
            Id = record.Id,
            MachineId = record.MachineId,
            ShiftId = shift.Id,
            ProductionDate = productionDate,
            OccurredAt = record.OccurredAt,
            StartTime = start,
            EndTime = start.AddMinutes(record.DurationMinutes),
            Category = record.Category,
            DurationMinutes = record.DurationMinutes,
            Reason = record.Reason,
            Remarks = record.Remarks,
            RecordedAt = record.RecordedAt
        };
    }

    private static string PeriodKey(DateOnly date, string shiftId) =>
        $"{date:yyyyMMdd}|{shiftId.ToUpperInvariant()}";
}
