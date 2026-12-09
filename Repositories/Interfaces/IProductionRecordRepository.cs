using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Repositories.Interfaces;

/// <summary>Persistence contract for production records.</summary>
public interface IProductionRecordRepository
{
    Task<IReadOnlyList<ProductionRecord>> GetAsync(
        DateOnly? productionDate = null,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default);

    /// <summary>Returns records for an inclusive date range without loading unrelated history.</summary>
    Task<IReadOnlyList<ProductionRecord>> GetRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ProductionRecord>> GetRecentAsync(
        int count,
        CancellationToken cancellationToken = default);

    Task<ProductionRecord?> GetByIdAsync(string id, CancellationToken cancellationToken = default);

    Task AddAsync(ProductionRecord record, CancellationToken cancellationToken = default);

    /// <summary>Replaces an existing record. Returns false when the id no longer exists.</summary>
    Task<bool> UpdateAsync(ProductionRecord record, CancellationToken cancellationToken = default);

    /// <summary>
    /// Reports whether a record already occupies the machine/date/shift slot. When
    /// editing, pass the record's own id as <paramref name="excludeRecordId"/> so a
    /// record does not conflict with itself.
    /// </summary>
    Task<bool> ExistsAsync(
        string machineId,
        DateOnly productionDate,
        string shiftId,
        string? excludeRecordId = null,
        CancellationToken cancellationToken = default);

    Task<int> CountForMachineAsync(string machineId, CancellationToken cancellationToken = default);
}
