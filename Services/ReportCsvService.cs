using System.Globalization;
using System.Text;
using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

public interface IReportCsvService
{
    string BuildCsv(ReportPageViewModel report);

    byte[] ToUtf8Bytes(string csv);
}

/// <summary>
/// Writes filtered report rows to CSV. Text cells are protected against formula
/// injection and all dates/numbers use invariant formatting so exports do not
/// depend on the browser or server culture.
/// </summary>
public sealed class ReportCsvService : IReportCsvService
{
    public string BuildCsv(ReportPageViewModel report)
    {
        return report.ReportType switch
        {
            ReportType.DailyProduction => BuildDaily(report),
            ReportType.MachinePerformance => BuildMachine(report),
            ReportType.ShiftPerformance => BuildShift(report),
            ReportType.Downtime => BuildDowntime(report),
            ReportType.OeeSummary => BuildSummary(report),
            _ => ""
        };
    }

    public byte[] ToUtf8Bytes(string csv)
    {
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(csv);
        var result = new byte[preamble.Length + body.Length];
        Buffer.BlockCopy(preamble, 0, result, 0, preamble.Length);
        Buffer.BlockCopy(body, 0, result, preamble.Length, body.Length);
        return result;
    }

    /// <summary>
    /// Prefixes spreadsheet control characters so a text value cannot execute as
    /// a formula when the CSV is opened in Excel or another spreadsheet tool.
    /// </summary>
    public static string SanitizeText(string? value)
    {
        var text = value ?? "";
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n')
        {
            return "'" + text;
        }

        return text;
    }

    public static string TextCell(string? value) => Escape(SanitizeText(value));

    public static string NumberCell(double value, string format = "0.##") =>
        Escape(value.ToString(format, CultureInfo.InvariantCulture));

    public static string IntegerCell(int value) =>
        Escape(value.ToString("0", CultureInfo.InvariantCulture));

    public static string DateCell(DateOnly value) =>
        Escape(value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

    private static string BuildDaily(ReportPageViewModel report)
    {
        var csv = NewBuilder();
        csv.AppendLine("Production Date,Machine Code,Machine Name,Shift,Planned Production Time (min),Operating Time (min),Total Production,Good Production,Rejected Production,Availability %,Performance %,Quality %,OEE %,Downtime (min),Data Source");

        foreach (var row in report.DailyRows)
        {
            csv.AppendLine(string.Join(',',
                DateCell(row.ProductionDate),
                TextCell(row.Machine.MachineCode),
                TextCell(row.Machine.MachineName),
                TextCell(row.Shift.ShiftName),
                IntegerCell(row.Metrics.PlannedProductionMinutes),
                IntegerCell(row.Metrics.OperatingTimeMinutes),
                IntegerCell(row.Metrics.TotalProductionCount),
                IntegerCell(row.Metrics.GoodProductionCount),
                IntegerCell(row.Metrics.RejectedProductionCount),
                NumberCell(row.Metrics.AvailabilityPercent),
                NumberCell(row.Metrics.PerformancePercent),
                NumberCell(row.Metrics.QualityPercent),
                NumberCell(row.Metrics.OeePercent),
                IntegerCell(row.Metrics.DowntimeMinutes),
                TextCell(row.DataSourceLabel)));
        }

        return csv.ToString();
    }

    private static string BuildMachine(ReportPageViewModel report)
    {
        var csv = NewBuilder();
        csv.AppendLine("Machine Code,Machine Name,Department,Production Line,Planned Production Time (min),Operating Time (min),Total Production,Good Production,Rejected Production,Availability %,Performance %,Quality %,OEE %,Downtime (min),Loss Contributors,Data Source");

        foreach (var row in report.MachineRows)
        {
            csv.AppendLine(string.Join(',',
                TextCell(row.Machine.MachineCode),
                TextCell(row.Machine.MachineName),
                TextCell(row.Machine.Department),
                TextCell(row.Machine.ProductionLine),
                IntegerCell(row.Metrics.PlannedProductionMinutes),
                IntegerCell(row.Metrics.OperatingTimeMinutes),
                IntegerCell(row.Metrics.TotalProductionCount),
                IntegerCell(row.Metrics.GoodProductionCount),
                IntegerCell(row.Metrics.RejectedProductionCount),
                NumberCell(row.Metrics.AvailabilityPercent),
                NumberCell(row.Metrics.PerformancePercent),
                NumberCell(row.Metrics.QualityPercent),
                NumberCell(row.Metrics.OeePercent),
                IntegerCell(row.Metrics.DowntimeMinutes),
                TextCell(row.LossContributors),
                TextCell(row.IncludesEnteredRecords ? "Entered records" : "Sample data")));
        }

        return csv.ToString();
    }

    private static string BuildShift(ReportPageViewModel report)
    {
        var csv = NewBuilder();
        csv.AppendLine("Shift,Shift Window,Machines,Planned Production Time (min),Operating Time (min),Total Production,Good Production,Rejected Production,Availability %,Performance %,Quality %,OEE %,Downtime (min),Data Source");

        foreach (var row in report.ShiftRows)
        {
            csv.AppendLine(string.Join(',',
                TextCell(row.Shift.ShiftName),
                TextCell(row.Shift.Window),
                IntegerCell(row.MachineCount),
                IntegerCell(row.Metrics.PlannedProductionMinutes),
                IntegerCell(row.Metrics.OperatingTimeMinutes),
                IntegerCell(row.Metrics.TotalProductionCount),
                IntegerCell(row.Metrics.GoodProductionCount),
                IntegerCell(row.Metrics.RejectedProductionCount),
                NumberCell(row.Metrics.AvailabilityPercent),
                NumberCell(row.Metrics.PerformancePercent),
                NumberCell(row.Metrics.QualityPercent),
                NumberCell(row.Metrics.OeePercent),
                IntegerCell(row.Metrics.DowntimeMinutes),
                TextCell(row.IncludesEnteredRecords ? "Entered records" : "Sample data")));
        }

        return csv.ToString();
    }

    private static string BuildDowntime(ReportPageViewModel report)
    {
        var csv = NewBuilder();
        csv.AppendLine("Production Date,Shift,Machine Code,Machine Name,Downtime Category,Duration (min),Reason,Data Source");

        foreach (var row in report.DowntimeRows)
        {
            csv.AppendLine(string.Join(',',
                DateCell(row.ProductionDate),
                TextCell(row.Shift.ShiftName),
                TextCell(row.Machine.MachineCode),
                TextCell(row.Machine.MachineName),
                TextCell(row.Record.Category.ToDisplayName()),
                IntegerCell(row.Record.DurationMinutes),
                TextCell(row.Record.Reason),
                TextCell(row.DataSourceLabel)));
        }

        return csv.ToString();
    }

    private static string BuildSummary(ReportPageViewModel report)
    {
        var csv = NewBuilder();
        csv.AppendLine("Metric,Target,Actual,Difference,Achievement %,Status,Basis");

        foreach (var row in report.TargetComparison)
        {
            csv.AppendLine(string.Join(',',
                TextCell(row.MetricName),
                NumberCell(row.TargetValue, row.Decimals == 0 ? "0" : "0.##"),
                NumberCell(row.ActualValue, row.Decimals == 0 ? "0" : "0.##"),
                NumberCell(row.Difference, row.Decimals == 0 ? "0" : "0.##"),
                NumberCell(row.AchievementPercent, "0.00"),
                TextCell(row.StatusLabel),
                TextCell(row.Basis)));
        }

        csv.AppendLine();
        csv.AppendLine("Loss Category,Loss Type,Recorded or Estimated,Minutes,Contribution %,Source");

        if (report.LossAnalysis is not null)
        {
            foreach (var category in report.LossAnalysis.Categories)
            {
                foreach (var item in category.Items)
                {
                    csv.AppendLine(string.Join(',',
                        TextCell(category.Name),
                        TextCell(item.LossType),
                        TextCell(item.IsEstimated ? "Estimated" : "Recorded"),
                        NumberCell(item.Minutes),
                        NumberCell(item.ContributionPercent, "0.00"),
                        TextCell(item.Source)));
                }
            }
        }

        csv.AppendLine();
        csv.AppendLine("Methodology Note");
        csv.AppendLine(TextCell(report.LossAnalysis?.MethodologyNote ?? "No calculated loss data is available for the selected filters."));

        return csv.ToString();
    }

    private static StringBuilder NewBuilder() => new();

    private static string Escape(string text)
    {
        if (text.IndexOfAny([',', '"', '\r', '\n']) < 0)
        {
            return text;
        }

        return $"\"{text.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }
}
