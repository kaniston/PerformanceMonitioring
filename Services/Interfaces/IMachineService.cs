using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services.Interfaces;

/// <summary>Application service contract for machine management.</summary>
public interface IMachineService
{
    Task<IReadOnlyList<Machine>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<Machine?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task<ServiceResult> CreateAsync(MachineRequest request, CancellationToken cancellationToken = default);

    Task<ServiceResult> UpdateAsync(string id, MachineRequest request, CancellationToken cancellationToken = default);

    Task<ServiceResult> SetActiveAsync(string id, bool isActive, CancellationToken cancellationToken = default);

    Task<ServiceResult> DeleteAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Counts the production and downtime records linked to a machine without loading
    /// the records themselves. Used by the machine list to avoid N+1 full-table reads.
    /// </summary>
    Task<(int ProductionCount, int DowntimeCount)> GetRecordCountsAsync(
        string machineId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductionRecord>> GetProductionRecordsAsync(
        string machineId,
        int count = 20,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DowntimeRecord>> GetDowntimeRecordsAsync(
        string machineId,
        int count = 20,
        CancellationToken cancellationToken = default);
}
