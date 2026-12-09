using System.Globalization;

namespace PerformanceMonitoring.Models;

/// <summary>
/// A configurable production shift. Shift C is an overnight shift: its end time is
/// before its start time and its end date is the day after the production date.
/// </summary>
public sealed class Shift
{
    /// <summary>Stable identifier used by production and downtime records (for example, "A").</summary>
    public required string Id { get; init; }

    /// <summary>Unique business code (for example, SHIFT-A).</summary>
    public required string ShiftCode { get; init; }

    /// <summary>Display name (for example, Shift A).</summary>
    public required string ShiftName { get; init; }

    public TimeOnly StartTime { get; init; }

    public TimeOnly EndTime { get; init; }

    public bool IsActive { get; init; } = true;

    /// <summary>True when the shift crosses midnight.</summary>
    public bool IsOvernight => EndTime < StartTime;

    /// <summary>Shift length in hours, including overnight shifts.</summary>
    public int DurationHours
    {
        get
        {
            var start = StartTime.ToTimeSpan();
            var end = EndTime.ToTimeSpan();
            if (IsOvernight)
            {
                end = end.Add(TimeSpan.FromDays(1));
            }

            return (int)(end - start).TotalHours;
        }
    }

    /// <summary>Human-readable shift window (for example, 06:00 – 14:00).</summary>
    public string Window =>
        $"{StartTime.ToString("HH:mm", CultureInfo.InvariantCulture)} – {EndTime.ToString("HH:mm", CultureInfo.InvariantCulture)}";
}
