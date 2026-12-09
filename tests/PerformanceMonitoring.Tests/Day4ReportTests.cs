using System.Text;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class Day4ReportTests
{
    private static readonly DateOnly FirstDate = new(2026, 12, 1);

    [Theory]
    [InlineData(ReportType.DailyProduction)]
    [InlineData(ReportType.MachinePerformance)]
    [InlineData(ReportType.ShiftPerformance)]
    [InlineData(ReportType.Downtime)]
    [InlineData(ReportType.OeeSummary)]
    public async Task ReportService_BuildsEveryReportType(ReportType reportType)
    {
        var context = Day4TestFactory.Create();

        var report = await context.ReportService.GetReportAsync(
            FirstDate,
            FirstDate.AddDays(1),
            reportType,
            machineId: null,
            shiftId: null);

        Assert.True(report.IsValid);
        Assert.Null(report.ErrorMessage);
        Assert.Equal(reportType, report.ReportType);
        Assert.Equal(FirstDate, report.StartDate);
        Assert.Equal(FirstDate.AddDays(1), report.EndDate);
        Assert.NotNull(report.Overall);
        Assert.True(report.HasData);
        Assert.True(report.DataRowCount > 0);
        Assert.Equal(6, report.EvaluatedShiftDays);
        Assert.True(report.IncludesSampleData);
        Assert.False(report.IncludesEnteredRecords);
        Assert.Equal(5, report.MachineRows.Count);
        Assert.Equal(3, report.ShiftRows.Count);
        Assert.Equal(30, report.DailyRows.Count);
        Assert.NotEmpty(report.DowntimeRows);
        Assert.Equal(5, report.TargetComparison.Count);
        Assert.NotNull(report.LossAnalysis);
        Assert.Equal(3, report.LossAnalysis!.Categories.Count);

        Assert.All(report.DailyRows, row => Assert.False(row.UsesEnteredRecords));
        Assert.All(report.DowntimeRows, row => Assert.False(row.UsesEnteredRecords));
        Assert.All(report.MachineRows, row => Assert.False(row.IncludesEnteredRecords));
        Assert.All(report.TargetComparison, row => Assert.False(string.IsNullOrWhiteSpace(row.Basis)));
    }

    [Fact]
    public async Task ReportService_AppliesMachineAndShiftFiltersToEverySection()
    {
        var context = Day4TestFactory.Create();

        var report = await context.ReportService.GetReportAsync(
            FirstDate,
            FirstDate.AddDays(1),
            ReportType.DailyProduction,
            machineId: "PNT-01",
            shiftId: "A");

        Assert.True(report.IsValid);
        Assert.Equal("pnt-01", report.MachineId);
        Assert.Equal("A", report.ShiftId);
        Assert.Equal("Painting Station 01", report.MachineLabel);
        Assert.Equal("Shift A", report.ShiftLabel);
        Assert.Equal(2, report.EvaluatedShiftDays);
        Assert.Equal(2, report.DailyRows.Count);
        Assert.All(report.DailyRows, row =>
        {
            Assert.Equal("pnt-01", row.Machine.Id);
            Assert.Equal("A", row.Shift.Id);
        });
        Assert.Single(report.MachineRows);
        Assert.Equal("pnt-01", report.MachineRows[0].Machine.Id);
        Assert.Single(report.ShiftRows);
        Assert.Equal("A", report.ShiftRows[0].Shift.Id);
        Assert.All(report.DowntimeRows, row => Assert.Equal("pnt-01", row.Machine.Id));
        Assert.All(report.DowntimeRows, row => Assert.Equal("A", row.Shift.Id));

        var productionTarget = Assert.Single(
            report.TargetComparison,
            row => row.MetricName == "Production");
        Assert.Equal(2 * 2800, productionTarget.TargetValue);
    }

    [Fact]
    public async Task ReportService_InvalidDateRangeReturnsFriendlyValidationError()
    {
        var context = Day4TestFactory.Create();

        var report = await context.ReportService.GetReportAsync(
            FirstDate.AddDays(2),
            FirstDate,
            ReportType.OeeSummary,
            machineId: null,
            shiftId: null);

        Assert.False(report.IsValid);
        Assert.Contains("Start date", report.ErrorMessage);
        Assert.Equal(ReportType.OeeSummary, report.ReportType);
        Assert.Null(report.Overall);
        Assert.Equal(0, report.DataRowCount);
        Assert.False(report.HasData);
        Assert.NotEmpty(report.MachineOptions);
        Assert.NotEmpty(report.ShiftOptions);
    }

    [Fact]
    public async Task ReportService_RangeLongerThanOneYearIsRejected()
    {
        var context = Day4TestFactory.Create();

        var report = await context.ReportService.GetReportAsync(
            new DateOnly(2020, 1, 1),
            FirstDate,
            ReportType.MachinePerformance,
            machineId: null,
            shiftId: null);

        Assert.False(report.IsValid);
        Assert.Contains("366", report.ErrorMessage);
        Assert.Null(report.Overall);
    }

    [Fact]
    public async Task ReportService_UsesSevenDayDefaultWindowWhenDatesAreMissing()
    {
        var context = Day4TestFactory.Create();
        var today = DateOnly.FromDateTime(DateTime.Today);

        var report = await context.ReportService.GetReportAsync(
            null,
            null,
            ReportType.ShiftPerformance,
            machineId: null,
            shiftId: null);

        Assert.True(report.IsValid);
        Assert.Equal(today, report.EndDate);
        Assert.Equal(today.AddDays(-6), report.StartDate);
        Assert.Equal(7 * 3, report.EvaluatedShiftDays);
    }

    [Fact]
    public async Task CsvExport_ContainsOnlyFilteredRowsAndInvariantFormatting()
    {
        var context = Day4TestFactory.Create();
        var report = await context.ReportService.GetReportAsync(
            FirstDate,
            FirstDate.AddDays(1),
            ReportType.DailyProduction,
            machineId: "asm-01",
            shiftId: "A");

        var csv = context.CsvService.BuildCsv(report);
        var lines = CsvLines(csv);

        Assert.Equal(1 + report.DailyRows.Count, lines.Length);
        Assert.Equal(3, lines.Length);
        Assert.StartsWith(
            "Production Date,Machine Code,Machine Name,Shift,Planned Production Time (min)",
            lines[0]);
        Assert.All(lines.Skip(1), line => Assert.Contains("ASM-01", line));
        Assert.All(lines.Skip(1), line => Assert.Contains("Shift A", line));
        Assert.DoesNotContain("PNT-01", csv);
        Assert.All(lines.Skip(1), line => Assert.EndsWith(",Sample", line));
    }

    [Fact]
    public async Task CsvExport_ProtectsTextCellsFromFormulaInjection()
    {
        var context = Day4TestFactory.Create();
        var machine = new Machine
        {
            Id = "malicious",
            MachineCode = "=1+1",
            MachineName = "@SUM(A1:A2)",
            Department = "+cmd|' /C calc'!A0",
            ProductionLine = "-2+3",
            IsActive = true,
            PlannedProductionMinutes = 480,
            IdealCycleTimeSeconds = 8
        };
        var metrics = context.Calculator.CalculateMachineWithOperatingTime(
            plannedProductionMinutes: 480,
            operatingTimeMinutes: 400,
            idealCycleTimeSeconds: 8,
            totalProductionCount: 1000,
            goodProductionCount: 980);
        var report = new ReportPageViewModel
        {
            ReportType = ReportType.MachinePerformance,
            MachineOptions = [machine],
            ShiftOptions = [],
            MachineRows =
            [
                new ReportMachineRow
                {
                    Machine = machine,
                    Metrics = metrics,
                    LossContributors = "=cmd|' /C calc'!A0",
                    IncludesEnteredRecords = false
                }
            ]
        };

        var csv = context.CsvService.BuildCsv(report);

        Assert.Contains("'=1+1", csv);
        Assert.Contains("'@SUM(A1:A2)", csv);
        Assert.Contains("'+cmd|' /C calc'!A0", csv);
        Assert.Contains("'-2+3", csv);
        Assert.DoesNotContain("\r\n=1+1", csv);
        Assert.DoesNotContain("\r\n@SUM", csv);
        Assert.DoesNotContain(",=cmd", csv);
    }

    [Theory]
    [InlineData("=SUM(A1:A2)", "'=SUM(A1:A2)")]
    [InlineData("+SUM(A1:A2)", "'+SUM(A1:A2)")]
    [InlineData("-1+2", "'-1+2")]
    [InlineData("@cmd", "'@cmd")]
    [InlineData("\tleading tab", "'\tleading tab")]
    [InlineData("\rleading CR", "'\rleading CR")]
    [InlineData("\nleading LF", "'\nleading LF")]
    [InlineData("normal, text", "normal, text")]
    public void CsvSanitizer_PrefixesSpreadsheetControlCharacters(string input, string expected)
    {
        Assert.Equal(expected, ReportCsvService.SanitizeText(input));
    }

    [Fact]
    public void CsvSanitizer_EscapesCommasQuotesAndLineBreaks()
    {
        Assert.Equal("plain", ReportCsvService.TextCell("plain"));
        Assert.Equal("\"a,b\"", ReportCsvService.TextCell("a,b"));
        Assert.Equal("\"a\"\"b\"", ReportCsvService.TextCell("a\"b"));
        Assert.Equal("\"line1\r\nline2\"", ReportCsvService.TextCell("line1\r\nline2"));
        Assert.Equal("", ReportCsvService.TextCell(null));
        Assert.Equal("42.5", ReportCsvService.NumberCell(42.5));
        Assert.Equal("2026-12-01", ReportCsvService.DateCell(FirstDate));
    }

    [Fact]
    public void ToUtf8Bytes_AddsUtf8BomAndPreservesContent()
    {
        var context = Day4TestFactory.Create();
        var bytes = context.CsvService.ToUtf8Bytes("A,B\r\n1,2\r\n");

        Assert.True(bytes.Length > 3);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        Assert.Equal("A,B\r\n1,2\r\n", Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
    }

    [Theory]
    [InlineData(ReportType.DailyProduction, "Production Date,")]
    [InlineData(ReportType.MachinePerformance, "Machine Code,")]
    [InlineData(ReportType.ShiftPerformance, "Shift,")]
    [InlineData(ReportType.Downtime, "Production Date,Shift,Machine Code,")]
    [InlineData(ReportType.OeeSummary, "Metric,Target,")]
    public void CsvExport_EmptyResultStillWritesHeaders(ReportType reportType, string expectedHeaderPrefix)
    {
        var context = Day4TestFactory.Create();
        var report = new ReportPageViewModel
        {
            ReportType = reportType,
            MachineOptions = [],
            ShiftOptions = []
        };

        var csv = context.CsvService.BuildCsv(report);
        var lines = CsvLines(csv);

        Assert.False(report.HasData);
        Assert.Equal(0, report.DataRowCount);
        Assert.NotEmpty(lines);
        Assert.StartsWith(expectedHeaderPrefix, lines[0]);

        if (reportType != ReportType.OeeSummary)
        {
            Assert.Single(lines);
        }
    }

    [Fact]
    public void ReportPageViewModel_ReportsEmptyDataForEveryType()
    {
        foreach (var reportType in Enum.GetValues<ReportType>())
        {
            var report = new ReportPageViewModel
            {
                ReportType = reportType,
                MachineOptions = [],
                ShiftOptions = []
            };

            Assert.False(report.HasData);
            Assert.Equal(0, report.DataRowCount);
        }
    }

    private static string[] CsvLines(string csv) =>
        csv.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
