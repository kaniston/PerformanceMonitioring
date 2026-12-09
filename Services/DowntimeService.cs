using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services.Interfaces;
using PerformanceMonitoring.Services.Validation;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Validates downtime events, calculates overnight-aware durations and stores them
/// through the repository abstraction (Neon PostgreSQL in the running application).
/// Overlapping events for the same machine/date/shift are rejected so downtime is not
/// double-counted.
/// </summary>
public sealed class DowntimeService : IDowntimeService
{
    private readonly IDowntimeRecordRepository _downtimeRepository;
    private readonly IMachineRepository _machineRepository;
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<DowntimeService> _logger;

    public DowntimeService(
        IDowntimeRecordRepository downtimeRepository,
        IMachineRepository machineRepository,
        IShiftRepository shiftRepository,
        ILogger<DowntimeService> logger)
    {
        _downtimeRepository = downtimeRepository;
        _machineRepository = machineRepository;
        _shiftRepository = shiftRepository;
        _logger = logger;
    }

    public async Task<ServiceResult> CreateAsync(
        DowntimeRecordRequest request,
        CancellationToken cancellationToken = default)
    {
        var machine = await _machineRepository.GetByIdAsync(request.MachineId, cancellationToken);
        var shift = await _shiftRepository.GetByIdAsync(request.ShiftId, cancellationToken);

        var validation = ProductionDataValidator.ValidateDowntimeRecord(
            machine,
            shift,
            request.ProductionDate,
            request.StartTime,
            request.EndTime,
            DateOnly.FromDateTime(DateTime.Today),
            out var durationMinutes);

        if (!validation.IsValid)
        {
            return ServiceResult.Failure(
                "Please correct the highlighted downtime fields.",
                validation.ToDictionary());
        }

        var overlaps = await _downtimeRepository.OverlapsAsync(
            request.MachineId,
            request.ProductionDate,
            request.ShiftId,
            request.StartTime,
            request.EndTime,
            cancellationToken);

        if (overlaps)
        {
            return ServiceResult.Failure(
                "Please correct the highlighted downtime fields.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["StartTime"] = ["This event overlaps an existing downtime record for the same machine, date and shift."]
                });
        }

        var now = DateTimeOffset.Now;
        var record = new DowntimeRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            MachineId = machine!.Id,
            ShiftId = shift!.Id,
            ProductionDate = request.ProductionDate,
            StartTime = request.StartTime,
            EndTime = request.EndTime,
            OccurredAt = ToOffset(request.ProductionDate, request.StartTime),
            Category = request.Category,
            DurationMinutes = durationMinutes,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
            Remarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim(),
            RecordedAt = now
        };

        await _downtimeRepository.AddAsync(record, cancellationToken);

        _logger.LogInformation(
            "Created downtime record {RecordId} for machine {MachineCode}, {ProductionDate}, shift {ShiftId}, category {Category}.",
            record.Id,
            machine.MachineCode,
            record.ProductionDate,
            record.ShiftId,
            record.Category);

        return ServiceResult.Success(
            $"Downtime record saved ({durationMinutes} min). It is stored in Neon PostgreSQL.");
    }

    public Task<IReadOnlyList<DowntimeRecord>> GetRecentAsync(
        int count = 25,
        CancellationToken cancellationToken = default) =>
        _downtimeRepository.GetRecentAsync(count, cancellationToken);

    public async Task<IReadOnlyList<DowntimeRecord>> GetForMachineAsync(
        string machineId,
        int count = 20,
        CancellationToken cancellationToken = default)
    {
        var records = await _downtimeRepository.GetAsync(machineId: machineId, cancellationToken: cancellationToken);
        return records
            .OrderByDescending(record => record.ProductionDate)
            .ThenBy(record => record.StartTime)
            .Take(Math.Max(0, count))
            .ToList();
    }

    private static DateTimeOffset ToOffset(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time);
        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    }
}
