namespace PerformanceMonitoring.Models;

/// <summary>Input required to create a downtime record through the service layer.</summary>
public sealed class DowntimeRecordRequest
{
    public required string MachineId { get; init; }
    public DateOnly ProductionDate { get; init; }
    public required string ShiftId { get; init; }
    public DowntimeCategory Category { get; init; }
    public TimeOnly StartTime { get; init; }
    public TimeOnly EndTime { get; init; }
    public string? Reason { get; init; }
    public string? Remarks { get; init; }
}
