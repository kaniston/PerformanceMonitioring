namespace PerformanceMonitoring.Models;

/// <summary>The five reports supported by the Day 4 reporting module.</summary>
public enum ReportType
{
    DailyProduction,
    MachinePerformance,
    ShiftPerformance,
    Downtime,
    OeeSummary
}

public static class ReportTypeExtensions
{
    public static string ToDisplayName(this ReportType type) => type switch
    {
        ReportType.DailyProduction => "Daily Production Report",
        ReportType.MachinePerformance => "Machine Performance Report",
        ReportType.ShiftPerformance => "Shift Performance Report",
        ReportType.Downtime => "Downtime Report",
        ReportType.OeeSummary => "OEE Summary Report",
        _ => type.ToString()
    };

    public static string ToShortName(this ReportType type) => type switch
    {
        ReportType.DailyProduction => "Daily production",
        ReportType.MachinePerformance => "Machine performance",
        ReportType.ShiftPerformance => "Shift performance",
        ReportType.Downtime => "Downtime",
        ReportType.OeeSummary => "OEE summary",
        _ => type.ToString()
    };

    public static string ToCsvFileSlug(this ReportType type) => type switch
    {
        ReportType.DailyProduction => "daily-production",
        ReportType.MachinePerformance => "machine-performance",
        ReportType.ShiftPerformance => "shift-performance",
        ReportType.Downtime => "downtime",
        ReportType.OeeSummary => "oee-summary",
        _ => "report"
    };
}

/// <summary>One machine/date/shift row in the daily production report.</summary>
public sealed class ReportDailyRow
{
    public required DateOnly ProductionDate { get; init; }
    public required Machine Machine { get; init; }
    public required Shift Shift { get; init; }
    public required OeeMetrics Metrics { get; init; }
    public bool UsesEnteredRecords { get; init; }
    public string DataSourceLabel => UsesEnteredRecords ? "Session" : "Sample";
}

/// <summary>One machine row in the machine performance report.</summary>
public sealed class ReportMachineRow
{
    public required Machine Machine { get; init; }
    public required OeeMetrics Metrics { get; init; }
    public required string LossContributors { get; init; }
    public bool IncludesEnteredRecords { get; init; }
}

/// <summary>One shift row in the shift performance report.</summary>
public sealed class ReportShiftRow
{
    public required Shift Shift { get; init; }
    public required OeeMetrics Metrics { get; init; }
    public int MachineCount { get; init; }
    public bool IncludesEnteredRecords { get; init; }
}

/// <summary>One recorded downtime event in the downtime report.</summary>
public sealed class ReportDowntimeRow
{
    public required DateOnly ProductionDate { get; init; }
    public required Shift Shift { get; init; }
    public required Machine Machine { get; init; }
    public required DowntimeRecord Record { get; init; }
    public bool UsesEnteredRecords { get; init; }
    public string DataSourceLabel => UsesEnteredRecords ? "Session" : "Sample";
}

/// <summary>Everything needed to render and export a filtered report.</summary>
public sealed class ReportPageViewModel
{
    public bool IsValid { get; init; } = true;
    public string? ErrorMessage { get; init; }

    public ReportType ReportType { get; init; } = ReportType.DailyProduction;
    public DateOnly StartDate { get; init; }
    public DateOnly EndDate { get; init; }
    public string MachineId { get; init; } = "";
    public string ShiftId { get; init; } = "";

    public required IReadOnlyList<Machine> MachineOptions { get; init; }
    public required IReadOnlyList<Shift> ShiftOptions { get; init; }
    public DemoTargets Targets { get; init; } = new();

    public OeeMetrics? Overall { get; init; }
    public IReadOnlyList<ReportDailyRow> DailyRows { get; init; } = [];
    public IReadOnlyList<ReportMachineRow> MachineRows { get; init; } = [];
    public IReadOnlyList<ReportShiftRow> ShiftRows { get; init; } = [];
    public IReadOnlyList<ReportDowntimeRow> DowntimeRows { get; init; } = [];
    public IReadOnlyList<TargetComparisonRow> TargetComparison { get; init; } = [];
    public LossAnalysisViewModel? LossAnalysis { get; init; }

    public bool IncludesSampleData { get; init; }
    public bool IncludesEnteredRecords { get; init; }
    public string DataSourceNote { get; init; } = "";
    public int EvaluatedShiftDays { get; init; }
    public DateTimeOffset GeneratedAt { get; init; } = DateTimeOffset.Now;

    public string MachineLabel =>
        string.IsNullOrWhiteSpace(MachineId)
            ? "All machines"
            : MachineOptions.FirstOrDefault(machine =>
                string.Equals(machine.Id, MachineId, StringComparison.OrdinalIgnoreCase))?.MachineName
              ?? "Selected machine";

    public string ShiftLabel =>
        string.IsNullOrWhiteSpace(ShiftId)
            ? "All shifts"
            : ShiftOptions.FirstOrDefault(shift =>
                string.Equals(shift.Id, ShiftId, StringComparison.OrdinalIgnoreCase))?.ShiftName
              ?? "Selected shift";

    public int DataRowCount => ReportType switch
    {
        ReportType.DailyProduction => DailyRows.Count,
        ReportType.MachinePerformance => MachineRows.Count,
        ReportType.ShiftPerformance => ShiftRows.Count,
        ReportType.Downtime => DowntimeRows.Count,
        ReportType.OeeSummary => TargetComparison.Count,
        _ => 0
    };

    public bool HasData => ReportType switch
    {
        ReportType.DailyProduction => DailyRows.Count > 0,
        ReportType.MachinePerformance => MachineRows.Count > 0,
        ReportType.ShiftPerformance => ShiftRows.Count > 0,
        ReportType.Downtime => DowntimeRows.Count > 0,
        ReportType.OeeSummary => Overall is not null,
        _ => false
    };
}
