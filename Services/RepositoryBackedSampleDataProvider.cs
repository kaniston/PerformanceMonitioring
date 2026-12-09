using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Keeps the Day 1/2 deterministic sample dashboard while allowing records entered
/// through the Day 3 demonstration modules to flow through the same service layer.
///
/// Rule: for a selected date and shift, if at least one entered production record
/// exists, the dashboard uses only entered records for that date and shift. If none
/// exist, it uses the deterministic sample dataset. Sample and entered records are
/// never mixed in one OEE calculation.
/// </summary>
public sealed class RepositoryBackedSampleDataProvider : ISampleDataProvider
{
    private readonly SampleDataProvider _sampleDataProvider;
    private readonly IMachineRepository _machineRepository;
    private readonly IProductionRecordRepository _productionRepository;
    private readonly IDowntimeRecordRepository _downtimeRepository;
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<RepositoryBackedSampleDataProvider> _logger;

    public RepositoryBackedSampleDataProvider(
        SampleDataProvider sampleDataProvider,
        IMachineRepository machineRepository,
        IProductionRecordRepository productionRepository,
        IDowntimeRecordRepository downtimeRepository,
        IShiftRepository shiftRepository,
        ILogger<RepositoryBackedSampleDataProvider> logger)
    {
        _sampleDataProvider = sampleDataProvider;
        _machineRepository = machineRepository;
        _productionRepository = productionRepository;
        _downtimeRepository = downtimeRepository;
        _shiftRepository = shiftRepository;
        _logger = logger;
    }

    public SampleDataset GetSampleDataset(string? shiftName = null, DateOnly? productionDate = null)
    {
        var selectedDate = productionDate ?? DateOnly.FromDateTime(DateTime.Today);
        var effectiveShiftName = string.IsNullOrWhiteSpace(shiftName) ? "Shift A" : shiftName;

        // The "All shifts" view keeps the established sample behaviour. Entered
        // records are deliberately not aggregated across shifts without an explicit
        // business rule for combining shift windows.
        if (string.Equals(effectiveShiftName, "All shifts", StringComparison.OrdinalIgnoreCase))
        {
            return _sampleDataProvider.GetSampleDataset(shiftName, productionDate);
        }

        var shift = _shiftRepository.GetByNameAsync(effectiveShiftName).GetAwaiter().GetResult();
        if (shift is null)
        {
            return _sampleDataProvider.GetSampleDataset(shiftName, productionDate);
        }

        // The in-memory repository methods complete synchronously. Blocking here
        // keeps the existing Day 1/2 sync provider contract; a database provider
        // should make ISampleDataProvider asynchronous in a later phase.
        var enteredRecords = _productionRepository
            .GetAsync(selectedDate, shift.Id)
            .GetAwaiter()
            .GetResult();

        if (enteredRecords.Count == 0)
        {
            return _sampleDataProvider.GetSampleDataset(shiftName, productionDate);
        }

        var machines = _machineRepository.GetAllAsync().GetAwaiter().GetResult();
        var machineLookup = machines.ToDictionary(machine => machine.Id, StringComparer.OrdinalIgnoreCase);

        var machineRecords = enteredRecords
            .Where(record => machineLookup.ContainsKey(record.MachineId))
            .GroupBy(record => record.MachineId, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var first = group.First();
                var master = machineLookup[group.Key];
                var planned = group.Sum(record => record.PlannedProductionTimeMinutes);
                var ideal = first.IdealCycleTimeSeconds > 0
                    ? first.IdealCycleTimeSeconds
                    : master.IdealCycleTimeSeconds;

                return new Machine
                {
                    Id = master.Id,
                    MachineCode = master.MachineCode,
                    MachineName = master.MachineName,
                    Department = master.Department,
                    ProductionLine = master.ProductionLine,
                    MachineType = master.MachineType,
                    IsActive = master.IsActive,
                    CreatedAt = master.CreatedAt,
                    UpdatedAt = master.UpdatedAt,
                    PlannedProductionMinutes = planned > 0 ? planned : master.PlannedProductionMinutes,
                    IdealCycleTimeSeconds = ideal
                };
            })
            .ToList();

        if (machineRecords.Count == 0)
        {
            return _sampleDataProvider.GetSampleDataset(shiftName, productionDate);
        }

        var includedIds = machineRecords
            .Select(machine => machine.Id)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var records = enteredRecords
            .Where(record => includedIds.Contains(record.MachineId))
            .ToList();

        var downtime = _downtimeRepository
            .GetAsync(selectedDate, shift.Id)
            .GetAwaiter()
            .GetResult()
            .Where(record => includedIds.Contains(record.MachineId))
            .ToList();

        var (shiftStart, shiftEnd) = GetShiftWindow(selectedDate, shift);

        _logger.LogInformation(
            "Using {RecordCount} entered production record(s) for {ProductionDate}, {ShiftName}; sample data is not mixed in.",
            records.Count,
            selectedDate,
            shift.ShiftName);

        return new SampleDataset
        {
            Machines = machineRecords,
            ProductionRecords = records,
            DowntimeRecords = downtime,
            ShiftStart = shiftStart,
            ShiftEnd = shiftEnd,
            DataSourceLabel = "In-memory demonstration records (session only)",
            UsesEnteredRecords = true
        };
    }

    private static (DateTimeOffset Start, DateTimeOffset End) GetShiftWindow(DateOnly productionDate, Shift shift)
    {
        var startLocal = productionDate.ToDateTime(shift.StartTime);
        var endDate = shift.IsOvernight ? productionDate.AddDays(1) : productionDate;
        var endLocal = endDate.ToDateTime(shift.EndTime);
        var offset = TimeZoneInfo.Local.GetUtcOffset(startLocal);

        return (
            new DateTimeOffset(startLocal, offset),
            new DateTimeOffset(endLocal, offset));
    }
}
