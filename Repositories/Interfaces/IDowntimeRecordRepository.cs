using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Repositories.Interfaces;

/// <summary>Persistence contract for downtime records.</summary>
public interface IDowntimeRecordRepository
{
    Task<IReadOnlyList<DowntimeRecord>> GetAsync(
        DateOnly? productionDate = null,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Returns downtime events for an inclusive date range.</summary>
    Task<IReadOnlyList<DowntimeRecord>> GetRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DowntimeRecord>> GetRecentAsync(
        int count,
        CancellationToken cancellationToken = default);

    Task AddAsync(DowntimeRecord record, CancellationToken cancellationToken = default);

    Task<bool> OverlapsAsync(
        string machineId,
        DateOnly productionDate,
        string shiftId,
        TimeOnly startTime,
        TimeOnly endTime,
        CancellationToken cancellationToken = default);

    Task<int> CountForMachineAsync(string machineId, CancellationToken cancellationToken = default);
}
