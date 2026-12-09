using PerformanceMonitoring.Data.InMemory;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Repositories.Implementations;

/// <summary>Demonstration repository backed by the process-local store.</summary>
public sealed class InMemoryShiftRepository : IShiftRepository
{
    private readonly DemoProductionDataStore _store;

    public InMemoryShiftRepository(DemoProductionDataStore store)
    {
        _store = store;
    }

    public Task<IReadOnlyList<Shift>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.GetShifts());
    }

    public Task<Shift?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.FindShift(id));
    }

    public Task<Shift?> GetByNameAsync(string shiftName, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.FindShiftByName(shiftName));
    }
}
