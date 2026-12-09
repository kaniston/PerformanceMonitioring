using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Services;

/// <summary>Application service for shift reference data.</summary>
public sealed class ShiftService : IShiftService
{
    private readonly IShiftRepository _shiftRepository;

    public ShiftService(IShiftRepository shiftRepository)
    {
        _shiftRepository = shiftRepository;
    }

    public async Task<IReadOnlyList<Shift>> GetActiveAsync(CancellationToken cancellationToken = default)
    {
        var shifts = await _shiftRepository.GetAllAsync(cancellationToken);
        return shifts
            .Where(shift => shift.IsActive)
            .OrderBy(shift => shift.StartTime)
            .ToList();
    }

    public Task<Shift?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
        _shiftRepository.GetByIdAsync(id, cancellationToken);
}
