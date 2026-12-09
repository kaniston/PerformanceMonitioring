namespace PerformanceMonitoring.Models;

/// <summary>Input required to create a production record through the service layer.</summary>
public sealed class ProductionRecordRequest
{
    public required string MachineId { get; init; }
    public DateOnly ProductionDate { get; init; }
    public required string ShiftId { get; init; }
    public int PlannedProductionTimeMinutes { get; init; }
    public int OperatingTimeMinutes { get; init; }
    public double IdealCycleTimeSeconds { get; init; }
    public int TotalProductionCount { get; init; }
    public int GoodProductionCount { get; init; }
    public int RejectedProductionCount { get; init; }
}
