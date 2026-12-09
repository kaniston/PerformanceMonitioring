using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>
/// One date/shift slice of a range query. A slice is calculated from either
/// persisted entered records or deterministic sample records, never a mixture.
/// </summary>
public sealed class OeeRangePeriod
{
    public required DateOnly ProductionDate { get; init; }
    public required Shift Shift { get; init; }
    public bool UsesEnteredRecords { get; init; }
    public required IReadOnlyList<Machine> Machines { get; init; }
    public required IReadOnlyList<ProductionRecord> ProductionRecords { get; init; }
    public required IReadOnlyList<DowntimeRecord> DowntimeRecords { get; init; }
    public required IReadOnlyDictionary<string, OeeMetrics> MachineMetrics { get; init; }
    public required OeeMetrics OverallMetrics { get; init; }

    public string DataSourceLabel => UsesEnteredRecords ? "Entered records" : "Sample data";
}

/// <summary>A filtered range of date/shift slices and its source composition.</summary>
public sealed class OeeRangeData
{
    public required DateOnly StartDate { get; init; }
    public required DateOnly EndDate { get; init; }
    public string? MachineId { get; init; }
    public string? ShiftId { get; init; }
    public required IReadOnlyList<Machine> Machines { get; init; }
    public required IReadOnlyList<Shift> Shifts { get; init; }
    public required IReadOnlyList<OeeRangePeriod> Periods { get; init; }
    public bool IncludesSampleData { get; init; }
    public bool IncludesEnteredRecords { get; init; }
    public int MachineShiftCount { get; init; }

    public string DataSourceNote
    {
        get
        {
            if (IncludesEnteredRecords && IncludesSampleData)
            {
                return "This range combines entered records, stored in Neon PostgreSQL, where they exist with deterministic sample records for other date/shift pairs. Sample and entered records are never mixed inside one date/shift calculation.";
            }

            if (IncludesEnteredRecords)
            {
                return "This range is calculated only from production and downtime records entered in this application and stored in Neon PostgreSQL.";
            }

            return "This range is calculated from deterministic fictional sample records. No live machine data is connected.";
        }
    }
}
