using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

public interface IOeeRangeService
{
    /// <summary>
    /// Builds validated OEE slices for an inclusive date range. A date/shift pair
    /// uses entered records when any production record exists, otherwise the
    /// deterministic sample dataset.
    /// </summary>
    Task<OeeRangeData> GetRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? machineId = null,
        string? shiftId = null,
        CancellationToken cancellationToken = default);
}
