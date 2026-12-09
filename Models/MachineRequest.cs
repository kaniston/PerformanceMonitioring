namespace PerformanceMonitoring.Models;

/// <summary>Input required to create or update machine master data.</summary>
public sealed class MachineRequest
{
    public required string MachineCode { get; init; }
    public required string MachineName { get; init; }
    public required string Department { get; init; }
    public required string ProductionLine { get; init; }
    public required string MachineType { get; init; }
    public bool IsActive { get; init; } = true;
    public int PlannedProductionMinutes { get; init; }
    public double IdealCycleTimeSeconds { get; init; }
}
