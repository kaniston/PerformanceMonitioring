using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services.Interfaces;

/// <summary>Application service contract for production data entry.</summary>
public interface IProductionEntryService
{
    Task<ServiceResult> CreateAsync(
        ProductionRecordRequest request,
        CancellationToken cancellationToken = default);

    /// <summary>Loads one persisted record for editing, or null when it no longer exists.</summary>
    Task<ProductionRecord?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates and replaces an existing persisted record. The machine/date/shift slot
    /// stays unique across all other records.
    /// </summary>
    Task<ServiceResult> UpdateAsync(
        string id,
        ProductionRecordRequest request,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductionRecord>> GetRecentAsync(
        int count = 25,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductionRecord>> GetForMachineAsync(
        string machineId,
        int count = 20,
        CancellationToken cancellationToken = default);
}
