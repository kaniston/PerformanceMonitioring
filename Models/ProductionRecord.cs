namespace PerformanceMonitoring.Models;

/// <summary>
/// One production record for a machine, date and shift. Quantities and times are
/// validated by the service layer before they can influence OEE calculations.
/// The Day 1/2 count aliases remain available for the existing dashboard code.
/// </summary>
public sealed class ProductionRecord
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public required string MachineId { get; init; }

    public DateOnly ProductionDate { get; init; }

    /// <summary>Foreign key to the shift definition (A, B or C).</summary>
    public string ShiftId { get; init; } = "A";

    public int PlannedProductionTimeMinutes { get; init; }

    public int OperatingTimeMinutes { get; init; }

    /// <summary>All units produced in the recorded period.</summary>
    public int TotalProductionCount { get; init; }

    /// <summary>Units that passed quality inspection.</summary>
    public int GoodProductionCount { get; init; }

    /// <summary>Units rejected by quality inspection.</summary>
    public int RejectedProductionCount { get; init; }

    public double IdealCycleTimeSeconds { get; init; }

    public required DateTimeOffset RecordedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }

    // Day 1/2 compatibility aliases.
    public int TotalCount => TotalProductionCount;
    public int GoodCount => GoodProductionCount;
    public int RejectedCount => RejectedProductionCount;
}
