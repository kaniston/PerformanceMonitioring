using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services.Interfaces;

/// <summary>
/// Application-facing contract for building the OEE dashboard. The
/// implementation owns the calculations; views only format the results.
/// A database-backed implementation can replace the sample provider later.
/// </summary>
public interface IOEEService
{
    Task<DashboardViewModel> GetDashboardAsync(
        string? shiftName = null,
        DateOnly? productionDate = null,
        CancellationToken cancellationToken = default);

    Task<MachineDetailsViewModel> GetMachineDetailsAsync(
        string machineId,
        string? shiftName = null,
        DateOnly? productionDate = null,
        CancellationToken cancellationToken = default);
}
