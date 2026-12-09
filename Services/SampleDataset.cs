using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>
/// The complete in-memory dataset used by the Day 1 prototype. It contains no
/// real production, employee, customer or company information.
/// </summary>
public sealed class SampleDataset
{
    public required IReadOnlyList<Machine> Machines { get; init; }
    public required IReadOnlyList<ProductionRecord> ProductionRecords { get; init; }
    public required IReadOnlyList<DowntimeRecord> DowntimeRecords { get; init; }
    public required DateTimeOffset ShiftStart { get; init; }
    public required DateTimeOffset ShiftEnd { get; init; }

    /// <summary>
    /// Optional display label supplied by a repository-backed provider. When null,
    /// the configured sample-data label is used.
    /// </summary>
    public string? DataSourceLabel { get; init; }

    /// <summary>True when this dataset contains records entered in the demonstration store.</summary>
    public bool UsesEnteredRecords { get; init; }
}
