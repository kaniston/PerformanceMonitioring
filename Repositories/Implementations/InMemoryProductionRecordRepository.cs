using PerformanceMonitoring.Data.InMemory;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Repositories.Implementations;

/// <summary>Demonstration repository backed by the process-local store.</summary>
public sealed class InMemoryProductionRecordRepository : IProductionRecordRepository
{
    private readonly DemoProductionDataStore _store;

    public InMemoryProductionRecordRepository(DemoProductionDataStore store)
    {
        _store = store;
    }

    public Task<IReadOnlyList<ProductionRecord>> GetAsync(
        DateOnly? productionDate = null,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.GetProductionRecords(productionDate, shiftId, machineId));
    }

    public Task<IReadOnlyList<ProductionRecord>> GetRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(
            _store.GetProductionRecordsInRange(startDate, endDate, shiftId, machineId));
    }

    public Task<IReadOnlyList<ProductionRecord>> GetRecentAsync(
        int count,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var records = _store.GetProductionRecords()
            .OrderByDescending(record => record.RecordedAt)
            .Take(Math.Max(0, count))
            .ToList();
        return Task.FromResult<IReadOnlyList<ProductionRecord>>(records);
    }

    public Task<ProductionRecord?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.FindProductionRecord(id));
    }

    public Task AddAsync(ProductionRecord record, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _store.AddProductionRecord(record);
        return Task.CompletedTask;
    }

    public Task<bool> UpdateAsync(ProductionRecord record, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.ReplaceProductionRecord(record));
    }

    public Task<bool> ExistsAsync(
        string machineId,
        DateOnly productionDate,
        string shiftId,
        string? excludeRecordId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(
            _store.ProductionRecordExists(machineId, productionDate, shiftId, excludeRecordId));
    }

    public Task<int> CountForMachineAsync(string machineId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.CountProductionRecords(machineId));
    }
}
