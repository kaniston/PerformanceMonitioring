using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services.Interfaces;

/// <summary>Application service contract for production data entry.</summary>
public interface IProductionEntryService
{
    Task<ServiceResult> CreateAsync(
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
