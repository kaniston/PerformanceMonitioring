using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>Shared inclusive date-range rules for analytics, reports and exports.</summary>
public static class DateRangeRules
{
    public const int MaxRangeDays = 366;

    public static bool TryNormalize(
        DateOnly? startDate,
        DateOnly? endDate,
        DateOnly defaultEndDate,
        int defaultWindowDays,
        out DateOnly start,
        out DateOnly end,
        out string? error)
    {
        end = endDate ?? defaultEndDate;
        start = startDate ?? end.AddDays(-(Math.Max(1, defaultWindowDays) - 1));
        error = null;

        if (start > end)
        {
            error = "Start date cannot be after end date.";
            return false;
        }

        if (end.DayNumber - start.DayNumber + 1 > MaxRangeDays)
        {
            error = $"The date range cannot exceed {MaxRangeDays} days. Narrow the selection and try again.";
            return false;
        }

        return true;
    }
}
