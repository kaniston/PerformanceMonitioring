using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class OeeCalculatorTests
{
    private readonly OeeCalculator _calculator = new();

    [Fact]
    public void CalculateMachine_WithValidInputs_ReturnsExpectedFormulaValues()
    {
        var metrics = _calculator.CalculateMachine(
            plannedProductionMinutes: 480,
            downtimeMinutes: 48,
            idealCycleTimeSeconds: 6.156,
            totalProductionCount: 4_000,
            goodProductionCount: 3_920);

        Assert.Equal(480, metrics.PlannedProductionMinutes);
        Assert.Equal(48, metrics.DowntimeMinutes);
        Assert.Equal(432, metrics.OperatingTimeMinutes);
        Assert.Equal(25_920, metrics.OperatingTimeSeconds);
        Assert.Equal(4_000, metrics.TotalProductionCount);
        Assert.Equal(3_920, metrics.GoodProductionCount);
        Assert.Equal(80, metrics.RejectedProductionCount);
        Assert.Equal(24_624, metrics.TheoreticalProductionSeconds);
        Assert.Equal(90d, metrics.AvailabilityPercent, 4);
        Assert.Equal(95d, metrics.PerformancePercent, 4);
        Assert.Equal(98d, metrics.QualityPercent, 4);
        Assert.Equal(83.79d, metrics.OeePercent, 4);
        Assert.Equal(2d, metrics.ScrapRatePercent, 4);
        Assert.Equal(10d, metrics.DowntimeSharePercent, 4);
        Assert.False(metrics.WasPerformanceCapped);
    }

    [Fact]
    public void CalculateMachine_WithNoOperatingTime_ReturnsZeroPerformanceAndOee()
    {
        var metrics = _calculator.CalculateMachine(480, 480, 5, 0, 0);

        Assert.Equal(0d, metrics.AvailabilityPercent, 4);
        Assert.Equal(0d, metrics.PerformancePercent, 4);
        Assert.Equal(0d, metrics.QualityPercent, 4);
        Assert.Equal(0d, metrics.OeePercent, 4);
        Assert.False(metrics.WasPerformanceCapped);
    }

    [Fact]
    public void CalculateMachine_WhenOutputImpliesMoreThanFullSpeed_CapsPerformanceAndFlagsData()
    {
        var metrics = _calculator.CalculateMachine(100, 50, 10, 1_000, 950);

        Assert.Equal(50d, metrics.AvailabilityPercent, 4);
        Assert.Equal(100d, metrics.PerformancePercent, 4);
        Assert.Equal(95d, metrics.QualityPercent, 4);
        Assert.Equal(47.5d, metrics.OeePercent, 4);
        Assert.True(metrics.WasPerformanceCapped);
    }

    [Theory]
    [InlineData(0, 0, 5, 10, 10)]
    [InlineData(-1, 0, 5, 10, 10)]
    [InlineData(480, -1, 5, 10, 10)]
    [InlineData(480, 481, 5, 10, 10)]
    [InlineData(480, 0, 0, 10, 10)]
    [InlineData(480, 0, -1, 10, 10)]
    [InlineData(480, 0, 5, -1, 0)]
    [InlineData(480, 0, 5, 10, -1)]
    [InlineData(480, 0, 5, 10, 11)]
    public void CalculateMachine_WithInvalidInputs_Throws(
        int plannedMinutes,
        int downtimeMinutes,
        double idealCycleSeconds,
        int totalCount,
        int goodCount)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _calculator.CalculateMachine(
                plannedMinutes,
                downtimeMinutes,
                idealCycleSeconds,
                totalCount,
                goodCount));
    }

    [Fact]
    public void CalculateAggregate_UsesWeightedTotalsInsteadOfAveragingPercentages()
    {
        var machineOne = _calculator.CalculateMachine(480, 48, 6.156, 4_000, 3_920);
        var machineTwo = _calculator.CalculateMachine(240, 12, 5, 2_000, 1_960);

        var aggregate = _calculator.CalculateAggregate([machineOne, machineTwo]);

        var naiveAverageOee = (machineOne.OeePercent + machineTwo.OeePercent) / 2d;

        Assert.Equal(720, aggregate.PlannedProductionMinutes);
        Assert.Equal(60, aggregate.DowntimeMinutes);
        Assert.Equal(660, aggregate.OperatingTimeMinutes);
        Assert.Equal(6_000, aggregate.TotalProductionCount);
        Assert.Equal(5_880, aggregate.GoodProductionCount);
        Assert.Equal(120, aggregate.RejectedProductionCount);
        Assert.Equal(34_624, aggregate.TheoreticalProductionSeconds);
        Assert.Equal(91.6667d, aggregate.AvailabilityPercent, 4);
        Assert.Equal(87.4343d, aggregate.PerformancePercent, 4);
        Assert.Equal(98d, aggregate.QualityPercent, 4);
        Assert.Equal(78.5452d, aggregate.OeePercent, 4);
        Assert.True(aggregate.OeePercent > naiveAverageOee);
    }

    [Fact]
    public void CalculateAggregate_WithNoMachines_Throws()
    {
        Assert.Throws<ArgumentException>(() => _calculator.CalculateAggregate([]));
    }

    [Fact]
    public void CalculateAggregate_PropagatesPerformanceCapFlag()
    {
        var capped = _calculator.CalculateMachine(100, 50, 10, 1_000, 950);
        var normal = _calculator.CalculateMachine(100, 10, 1, 10, 10);

        var aggregate = _calculator.CalculateAggregate([capped, normal]);

        Assert.True(aggregate.WasPerformanceCapped);
        Assert.Equal(100d, aggregate.PerformancePercent, 4);
    }
}
