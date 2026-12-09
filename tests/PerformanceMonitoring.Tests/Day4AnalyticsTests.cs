using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class Day4AnalyticsTests
{
    private static readonly DateOnly FirstDate = new(2026, 12, 1);

    [Fact]
    public async Task RangeService_FiltersByMachineAndShift()
    {
        var context = Day4TestFactory.Create();

        var data = await context.RangeService.GetRangeAsync(
            FirstDate,
            FirstDate.AddDays(1),
            machineId: "asm-01",
            shiftId: "A");

        Assert.Equal(2, data.Periods.Count);
        Assert.All(data.Periods, period => Assert.Equal("A", period.Shift.Id));
        Assert.All(data.Periods, period => Assert.Single(period.Machines));
        Assert.All(data.Periods, period => Assert.Equal("asm-01", period.Machines[0].Id));
        Assert.All(data.Periods, period => Assert.True(period.MachineMetrics.ContainsKey("asm-01")));
        Assert.Equal(2, data.MachineShiftCount);
    }

    [Fact]
    public async Task RangeService_UsesEnteredRecordsOnlyForTheirOwnDateShift()
    {
        var context = Day4TestFactory.Create();
        context.Store.AddProductionRecord(new ProductionRecord
        {
            MachineId = "asm-01",
            ProductionDate = FirstDate,
            ShiftId = "A",
            PlannedProductionTimeMinutes = 480,
            OperatingTimeMinutes = 420,
            IdealCycleTimeSeconds = 10,
            TotalProductionCount = 2000,
            GoodProductionCount = 1900,
            RejectedProductionCount = 100,
            RecordedAt = new DateTimeOffset(2026, 12, 1, 14, 0, 0, TimeSpan.Zero)
        });

        var data = await context.RangeService.GetRangeAsync(
            FirstDate,
            FirstDate.AddDays(1),
            machineId: "asm-01",
            shiftId: "A");

        var entered = Assert.Single(data.Periods, period => period.ProductionDate == FirstDate);
        var sample = Assert.Single(data.Periods, period => period.ProductionDate == FirstDate.AddDays(1));

        Assert.True(entered.UsesEnteredRecords);
        Assert.False(sample.UsesEnteredRecords);
        Assert.Equal(480, entered.MachineMetrics["asm-01"].PlannedProductionMinutes);
        Assert.Equal(2000, entered.MachineMetrics["asm-01"].TotalProductionCount);
        Assert.True(data.IncludesEnteredRecords);
        Assert.True(data.IncludesSampleData);
    }

    [Fact]
    public async Task TrendBuilder_BuildsDailyWeeklyAndMonthlyBucketsFromInputs()
    {
        var context = Day4TestFactory.Create();
        var data = await context.RangeService.GetRangeAsync(
            FirstDate,
            FirstDate.AddDays(20),
            machineId: null,
            shiftId: "A");

        var daily = OeeTrendBuilder.BuildDaily(data.Periods, context.Calculator);
        var weekly = OeeTrendBuilder.BuildWeekly(data.Periods, context.Calculator);
        var monthly = OeeTrendBuilder.BuildMonthly(data.Periods, context.Calculator);

        Assert.Equal(21, daily.Count);
        Assert.Equal(4, weekly.Count);
        Assert.Single(monthly);

        var periodTotal = data.Periods.Sum(period => period.OverallMetrics.TotalProductionCount);
        Assert.Equal(periodTotal, daily.Sum(point => point.TotalProductionCount));
        Assert.Equal(periodTotal, weekly.Sum(point => point.TotalProductionCount));
        Assert.Equal(periodTotal, monthly.Sum(point => point.TotalProductionCount));
        Assert.All(daily, point => Assert.InRange(point.OeePercent, 0d, 100d));
        Assert.Equal(FirstDate, daily[0].PeriodStart);
    }

    [Fact]
    public async Task AnalyticsService_ReturnsComparisonsTargetsProductionAndLosses()
    {
        var context = Day4TestFactory.Create();

        var model = await context.AnalyticsService.GetAnalyticsAsync(
            FirstDate,
            FirstDate.AddDays(1),
            machineId: null,
            shiftId: null);

        Assert.True(model.IsValid);
        Assert.NotNull(model.Overall);
        Assert.Equal(2, model.DailyTrend.Count);
        Assert.Equal(3, model.ShiftComparison.Count);
        Assert.Equal(5, model.MachineComparison.Count);
        Assert.Equal(5, model.TargetComparison.Count);
        Assert.NotNull(model.Production);
        Assert.NotNull(model.LossAnalysis);
        Assert.Equal(3, model.LossAnalysis!.Categories.Count);
        Assert.Equal(5, model.LossAnalysis.MachineRows.Count);
        Assert.True(model.IncludesSampleData);
        Assert.False(model.IncludesEnteredRecords);
        Assert.Equal(30, model.EvaluatedMachineShifts);
        Assert.Equal(30 * 2800, model.Production!.TargetUnits);
        Assert.Contains("target", model.Production.TargetBasis, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AnalyticsService_InvalidDateRangeReturnsFriendlyError()
    {
        var context = Day4TestFactory.Create();

        var model = await context.AnalyticsService.GetAnalyticsAsync(
            FirstDate.AddDays(5),
            FirstDate,
            machineId: null,
            shiftId: null);

        Assert.False(model.IsValid);
        Assert.Contains("Start date", model.ErrorMessage);
        Assert.Null(model.Overall);
        Assert.Empty(model.DailyTrend);
    }

    [Fact]
    public async Task AnalyticsService_DateRangeLongerThanOneYearIsRejected()
    {
        var context = Day4TestFactory.Create();

        var model = await context.AnalyticsService.GetAnalyticsAsync(
            new DateOnly(2020, 1, 1),
            new DateOnly(2026, 12, 1),
            machineId: null,
            shiftId: null);

        Assert.False(model.IsValid);
        Assert.Contains("366", model.ErrorMessage);
    }

    [Fact]
    public async Task LossAnalysis_ClassifiesRecordedAndEstimatedLosses()
    {
        var context = Day4TestFactory.Create();
        var data = await context.RangeService.GetRangeAsync(
            FirstDate,
            FirstDate,
            machineId: null,
            shiftId: null);
        var overall = context.Calculator.CalculateAggregate(
            data.Periods.Select(period => period.OverallMetrics));

        var losses = new LossAnalysisService().Build(data, overall);

        Assert.Equal(3, losses.Categories.Count);
        Assert.Equal("Availability Losses", losses.Categories[0].Name);
        Assert.Equal("Performance Losses", losses.Categories[1].Name);
        Assert.Equal("Quality Losses", losses.Categories[2].Name);
        Assert.True(losses.TotalLossMinutes > 0);
        Assert.True(losses.RecordedLossMinutes > 0);
        Assert.True(losses.EstimatedLossMinutes > 0);
        Assert.Equal(
            losses.TotalLossMinutes,
            losses.Categories.Sum(category => category.TotalMinutes),
            precision: 6);
        Assert.NotNull(losses.LargestCategory);
        Assert.NotNull(losses.LargestItem);
        Assert.Contains("estimated", losses.MethodologyNote, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("not separately", losses.MethodologyNote, StringComparison.OrdinalIgnoreCase);

        var availabilityItems = losses.Categories[0].Items;
        Assert.NotEmpty(availabilityItems);
        Assert.All(availabilityItems, item => Assert.False(item.IsEstimated));

        var qualityItems = losses.Categories[2].Items;
        Assert.Contains(qualityItems, item => item.IsEstimated && item.EstimatedQuantity > 0);
        Assert.All(
            losses.Categories.SelectMany(category => category.Items).Where(item => item.IsEstimated),
            item => Assert.Contains("Estimated", item.Source, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TargetComparison_ScalesProductionTargetAndRatesAchievement()
    {
        var calculator = new OeeCalculator();
        var metrics = calculator.CalculateMachineWithOperatingTime(
            plannedProductionMinutes: 1000,
            operatingTimeMinutes: 900,
            idealCycleTimeSeconds: 60,
            totalProductionCount: 800,
            goodProductionCount: 760);
        var targets = new DemoTargets
        {
            OeeTargetPercent = 85,
            AvailabilityTargetPercent = 90,
            PerformanceTargetPercent = 95,
            QualityTargetPercent = 99,
            ProductionTargetUnitsPerMachineShift = 100
        };

        var rows = TargetComparisonBuilder.Build(
            metrics,
            targets,
            new OeeSettings(),
            machineShiftCount: 2);

        Assert.Equal(5, rows.Count);
        var production = Assert.Single(rows, row => row.MetricName == "Production");
        Assert.Equal(200, production.TargetValue);
        Assert.Equal(800, production.ActualValue);
        Assert.Equal(600, production.Difference);
        Assert.Equal(400d, production.AchievementPercent, precision: 6);
        Assert.Equal(PerformanceRating.Good, production.Status);

        var oee = Assert.Single(rows, row => row.MetricName == "OEE");
        Assert.Equal(PerformanceRating.Warning, oee.Status);
        Assert.Equal(-9d, oee.Difference, precision: 6);
    }

    [Fact]
    public void DemoTargetStore_UpdatesSessionValuesAndRejectsInvalidTargets()
    {
        var store = new DemoTargetStore(
            Options.Create(new OeeSettings()),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<DemoTargetStore>.Instance);

        var valid = store.UpdateTargets(new DemoTargetUpdate
        {
            OeeTargetPercent = 88,
            AvailabilityTargetPercent = 92,
            PerformanceTargetPercent = 96,
            QualityTargetPercent = 99.5,
            ProductionTargetUnitsPerMachineShift = 3000
        });

        Assert.True(valid.Succeeded);
        var targets = store.GetTargets();
        Assert.Equal(88, targets.OeeTargetPercent);
        Assert.Equal(3000, targets.ProductionTargetUnitsPerMachineShift);
        Assert.NotNull(targets.LastUpdatedAt);
        Assert.Contains("session", valid.Message, StringComparison.OrdinalIgnoreCase);

        var invalid = store.UpdateTargets(new DemoTargetUpdate
        {
            OeeTargetPercent = 50,
            AvailabilityTargetPercent = 92,
            PerformanceTargetPercent = 96,
            QualityTargetPercent = 99.5,
            ProductionTargetUnitsPerMachineShift = 3000
        });

        Assert.False(invalid.Succeeded);
        Assert.Contains(nameof(DemoTargetUpdate.OeeTargetPercent), invalid.Errors.Keys);
        Assert.Equal(88, store.GetTargets().OeeTargetPercent);
    }
}
