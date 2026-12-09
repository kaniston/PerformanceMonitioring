namespace PerformanceMonitoring.Models;

/// <summary>
/// Loss categories used for the OEE downtime analysis.
/// </summary>
public enum DowntimeCategory
{
    MachineBreakdown,
    Changeover,
    MaterialShortage,
    QualityIssues,
    PlannedMaintenance,
    OperatorStoppage,
    OtherDowntime
}

/// <summary>
/// A recorded loss event. Durations are validated before OEE is calculated.
/// StartTime and EndTime support overnight shift handling; OccurredAt remains the
/// Day 1/2 display field used by the existing dashboard.
/// </summary>
public sealed class DowntimeRecord
{
    public string Id { get; init; } = Guid.NewGuid().ToString("N");

    public required string MachineId { get; init; }

    /// <summary>Foreign key to the shift definition (A, B or C).</summary>
    public string ShiftId { get; init; } = "A";

    public DateOnly ProductionDate { get; init; }

    public required DateTimeOffset OccurredAt { get; init; }

    /// <summary>Local start time within the production date (or the following day for an overnight shift).</summary>
    public TimeOnly StartTime { get; init; }

    /// <summary>Local end time. May be earlier than StartTime for an overnight event.</summary>
    public TimeOnly EndTime { get; init; }

    public required DowntimeCategory Category { get; init; }

    /// <summary>Loss duration in minutes. Must be greater than zero.</summary>
    public int DurationMinutes { get; init; }

    /// <summary>Human-readable context for the loss event.</summary>
    public string? Reason { get; init; }

    public string? Remarks { get; init; }

    public DateTimeOffset RecordedAt { get; init; }
}

public static class DowntimeCategoryExtensions
{
    /// <summary>Returns the label used for analysis and charts.</summary>
    public static string ToDisplayName(this DowntimeCategory category) => category switch
    {
        DowntimeCategory.MachineBreakdown => "Machine Breakdown",
        DowntimeCategory.Changeover => "Changeover",
        DowntimeCategory.MaterialShortage => "Material Shortage",
        DowntimeCategory.QualityIssues => "Quality Issues",
        DowntimeCategory.PlannedMaintenance => "Planned Maintenance",
        DowntimeCategory.OperatorStoppage => "Operator-Related Stoppage",
        DowntimeCategory.OtherDowntime => "Other Downtime",
        _ => category.ToString()
    };

    /// <summary>Lower-case key used by chart and legend CSS variables.</summary>
    public static string ToCssKey(this DowntimeCategory category) =>
        category.ToString().ToLowerInvariant();
}
