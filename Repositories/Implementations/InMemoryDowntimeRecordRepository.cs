using PerformanceMonitoring.Data.InMemory;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Repositories.Implementations;

/// <summary>Demonstration repository backed by the process-local store.</summary>
public sealed class InMemoryDowntimeRecordRepository : IDowntimeRecordRepository
{
    private readonly DemoProductionDataStore _store;

    public InMemoryDowntimeRecordRepository(DemoProductionDataStore store)
    {
        _store = store;
    }

    public Task<IReadOnlyList<DowntimeRecord>> GetAsync(
        DateOnly? productionDate = null,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.GetDowntimeRecords(productionDate, shiftId, machineId));
    }

    public Task<IReadOnlyList<DowntimeRecord>> GetRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(
            _store.GetDowntimeRecordsInRange(startDate, endDate, shiftId, machineId));
    }

    public Task<IReadOnlyList<DowntimeRecord>> GetRecentAsync(
        int count,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var records = _store.GetDowntimeRecords()
            .OrderByDescending(record => record.RecordedAt)
            .Take(Math.Max(0, count))
            .ToList();
        return Task.FromResult<IReadOnlyList<DowntimeRecord>>(records);
    }

    public Task AddAsync(DowntimeRecord record, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _store.AddDowntimeRecord(record);
        return Task.CompletedTask;
    }

    public Task<bool> OverlapsAsync(
        string machineId,
        DateOnly productionDate,
        string shiftId,
        TimeOnly startTime,
        TimeOnly endTime,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.DowntimeOverlaps(machineId, productionDate, shiftId, startTime, endTime));
    }

    public Task<int> CountForMachineAsync(string machineId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.CountDowntimeRecords(machineId));
    }
}
