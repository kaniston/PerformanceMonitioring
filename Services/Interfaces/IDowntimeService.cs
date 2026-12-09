using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services.Interfaces;

/// <summary>Application service contract for downtime data entry.</summary>
public interface IDowntimeService
{
    Task<ServiceResult> CreateAsync(
        DowntimeRecordRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DowntimeRecord>> GetRecentAsync(
        int count = 25,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DowntimeRecord>> GetForMachineAsync(
        string machineId,
        int count = 20,
        CancellationToken cancellationToken = default);
}
