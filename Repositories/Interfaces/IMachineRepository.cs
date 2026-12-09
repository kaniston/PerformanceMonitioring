using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Repositories.Interfaces;

/// <summary>Persistence contract for machine master data.</summary>
public interface IMachineRepository
{
    Task<IReadOnlyList<Machine>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Machine?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<Machine?> GetByCodeAsync(string machineCode, CancellationToken cancellationToken = default);

    Task AddAsync(Machine machine, CancellationToken cancellationToken = default);

    Task<bool> UpdateAsync(Machine machine, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
