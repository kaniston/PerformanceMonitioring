namespace PerformanceMonitoring.Models;

/// <summary>A machine row in the machine management list.</summary>
public sealed class MachineListItem
{
    public required Machine Machine { get; init; }
    public int ProductionRecordCount { get; init; }
    public int DowntimeRecordCount { get; init; }
    public bool IsSeeded { get; init; }
    public bool CanDelete => !IsSeeded && ProductionRecordCount == 0 && DowntimeRecordCount == 0;
}

/// <summary>Machine management detail page data.</summary>
public sealed class MachineDetailsPageViewModel
{
    public required Machine Machine { get; init; }
    public required IReadOnlyList<ProductionRecord> ProductionRecords { get; init; }
    public required IReadOnlyList<DowntimeRecord> DowntimeRecords { get; init; }
    public required IReadOnlyDictionary<string, string> ShiftNames { get; init; }
    public bool IsSeeded { get; init; }
}

/// <summary>A production record prepared for display with machine and shift names.</summary>
public sealed class ProductionHistoryItem
{
    public required ProductionRecord Record { get; init; }
    public required string MachineCode { get; init; }
    public required string MachineName { get; init; }
    public required string ShiftName { get; init; }
}

/// <summary>A downtime record prepared for display with machine and shift names.</summary>
public sealed class DowntimeHistoryItem
{
    public required DowntimeRecord Record { get; init; }
    public required string MachineCode { get; init; }
    public required string MachineName { get; init; }
    public required string ShiftName { get; init; }
}
