namespace PerformanceMonitoring.Configuration;

/// <summary>
/// Presentation-level settings that describe the demo plant and its shifts.
/// In a later phase these values would come from a plant master-data store.
/// </summary>
public sealed class DashboardSettings
{
    public const string SectionName = "DashboardSettings";

    /// <summary>Display name of the fictional plant.</summary>
    public string PlantName { get; set; } = "Demo Plant 01";

    /// <summary>A short description shown in navigation and supporting text.</summary>
    public string PlantSubtitle { get; set; } = "Automotive Manufacturing Facility";

    /// <summary>The name of the currently selected shift.</summary>
    public string ShiftName { get; set; } = "Shift A";

    /// <summary>Hour of day (0-23) at which the sampled shift starts (Shift A).</summary>
    public int ShiftStartHour { get; set; } = 6;

    /// <summary>Length of the sampled shift in hours (Shift A is 8 hours).</summary>
    public int ShiftDurationHours { get; set; } = 8;

    /// <summary>Shift configuration plant.</summary>
    public ShiftConfiguration Shifts { get; set; } = new ShiftConfiguration();

    /// <summary>Label that makes the data origin unambiguous in the UI.</summary>
    public string DataSourceLabel { get; set; } = "In-memory sample dataset";

    /// <summary>True while the application is running on fictional sample data.</summary>
    public bool IsSampleData { get; set; } = true;

    /// <summary>Gets the start hour for the selected shift.</summary>
    public int SelectedShiftStartHour => Shifts.GetStartHour(ShiftName);

    /// <summary>Gets the duration in hours for the selected shift.</summary>
    public int SelectedShiftDurationHours => Shifts.GetDurationHours(ShiftName);

    /// <summary>Gets the end hour for the selected shift (handles overnight shifts).</summary>
    public int SelectedShiftEndHour => Shifts.GetEndHour(ShiftName);
}

/// <summary>
/// Configuration for plant shifts. Keep this separate so company timings
/// can be changed later without touching UI or calculation code.
/// </summary>
public sealed class ShiftConfiguration
{
    /// <summary>Shift A: 06:00–14:00</summary>
    public const string ShiftA = "Shift A";
    /// <summary>Shift B: 14:00–22:00</summary>
    public const string ShiftB = "Shift B";
    /// <summary>Shift C: 22:00–06:00</summary>
    public const string ShiftC = "Shift C";

    private static readonly Dictionary<string, ShiftInfo> _shiftMap = new(StringComparer.OrdinalIgnoreCase)
    {
        [ShiftA] = new ShiftInfo(6, 14, 8),
        [ShiftB] = new ShiftInfo(14, 22, 8),
        [ShiftC] = new ShiftInfo(22, 32, 8, true), // overnight: 22:00-06:00
    };

    /// <summary>Gets the start hour for a shift name.</summary>
    public int GetStartHour(string shiftName) => _shiftMap.TryGetValue(shiftName, out var info) ? info.StartHour : 6;

    /// <summary>Gets the end hour for a shift name.</summary>
    public int GetEndHour(string shiftName) => _shiftMap.TryGetValue(shiftName, out var info) ? info.EndHour : 14;

    /// <summary>Gets the duration in hours for a shift name.</summary>
    public int GetDurationHours(string shiftName) => _shiftMap.TryGetValue(shiftName, out var info) ? info.DurationHours : 8;

    /// <summary>Gets all available shift names.</summary>
    public IReadOnlyList<string> GetShiftNames() => _shiftMap.Keys.ToList();
}

/// <summary>
/// Information about a single shift.
/// </summary>
public struct ShiftInfo
{
    public readonly int StartHour;
    public readonly int EndHour;
    public readonly int DurationHours;
    public readonly bool IsOvernight;

    public ShiftInfo(int startHour, int endHour, int durationHours, bool isOvernight = false)
    {
        StartHour = startHour;
        EndHour = endHour;
        DurationHours = durationHours;
        IsOvernight = isOvernight;
    }
}
