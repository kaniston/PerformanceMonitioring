using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Repositories.Interfaces;

/// <summary>Persistence contract for shift definitions.</summary>
public interface IShiftRepository
{
    Task<IReadOnlyList<Shift>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Shift?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<Shift?> GetByNameAsync(string shiftName, CancellationToken cancellationToken = default);
}
