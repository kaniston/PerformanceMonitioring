using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services.Interfaces;

/// <summary>Application service contract for shift reference data.</summary>
public interface IShiftService
{
    Task<IReadOnlyList<Shift>> GetActiveAsync(CancellationToken cancellationToken = default);

    Task<Shift?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
}
