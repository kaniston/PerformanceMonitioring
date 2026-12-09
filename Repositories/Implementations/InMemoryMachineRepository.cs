using PerformanceMonitoring.Data.InMemory;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Repositories.Implementations;

/// <summary>Demonstration repository backed by the process-local store.</summary>
public sealed class InMemoryMachineRepository : IMachineRepository
{
    private readonly DemoProductionDataStore _store;

    public InMemoryMachineRepository(DemoProductionDataStore store)
    {
        _store = store;
    }

    public Task<IReadOnlyList<Machine>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.GetMachines());
    }

    public Task<Machine?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.FindMachine(id));
    }

    public Task<Machine?> GetByCodeAsync(string machineCode, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.FindMachineByCode(machineCode));
    }

    public Task AddAsync(Machine machine, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _store.AddMachine(machine);
        return Task.CompletedTask;
    }

    public Task<bool> UpdateAsync(Machine machine, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.ReplaceMachine(machine));
    }

    public Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_store.RemoveMachine(id));
    }
}
