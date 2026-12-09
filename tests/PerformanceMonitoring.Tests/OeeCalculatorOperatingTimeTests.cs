using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class OeeCalculatorOperatingTimeTests
{
    private readonly OeeCalculator _calculator = new();

    [Fact]
    public void CalculateMachineWithOperatingTime_UsesExplicitOperatingTime()
    {
        var metrics = _calculator.CalculateMachineWithOperatingTime(
            plannedProductionMinutes: 480,
            operatingTimeMinutes: 432,
            idealCycleTimeSeconds: 6.156,
            totalProductionCount: 4_000,
            goodProductionCount: 3_920);

        Assert.Equal(480, metrics.PlannedProductionMinutes);
        Assert.Equal(432, metrics.OperatingTimeMinutes);
        Assert.Equal(48, metrics.DowntimeMinutes);
        Assert.Equal(90d, metrics.AvailabilityPercent, 4);
        Assert.Equal(95d, metrics.PerformancePercent, 4);
        Assert.Equal(98d, metrics.QualityPercent, 4);
        Assert.Equal(83.79d, metrics.OeePercent, 4);
    }

    [Fact]
    public void CalculateMachineWithOperatingTime_WithZeroOperatingTime_ReturnsZeroPerformance()
    {
        var metrics = _calculator.CalculateMachineWithOperatingTime(
            plannedProductionMinutes: 480,
            operatingTimeMinutes: 0,
            idealCycleTimeSeconds: 8,
            totalProductionCount: 100,
            goodProductionCount: 90);

        Assert.Equal(0d, metrics.AvailabilityPercent);
        Assert.Equal(0d, metrics.PerformancePercent);
        Assert.Equal(90d, metrics.QualityPercent, 4);
        Assert.Equal(0d, metrics.OeePercent);
    }

    [Fact]
    public void CalculateMachineWithOperatingTime_WithNoOutput_ReturnsZeroQuality()
    {
        var metrics = _calculator.CalculateMachineWithOperatingTime(
            plannedProductionMinutes: 480,
            operatingTimeMinutes: 400,
            idealCycleTimeSeconds: 8,
            totalProductionCount: 0,
            goodProductionCount: 0);

        Assert.Equal(0d, metrics.QualityPercent);
        Assert.Equal(0d, metrics.OeePercent);
    }

    [Fact]
    public void CalculateMachineWithOperatingTime_RejectsOperatingTimeAbovePlanned()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            _calculator.CalculateMachineWithOperatingTime(
                plannedProductionMinutes: 480,
                operatingTimeMinutes: 481,
                idealCycleTimeSeconds: 8,
                totalProductionCount: 100,
                goodProductionCount: 90));
    }

    [Fact]
    public void CalculateMachine_DelegatesToTheSameFormulaAsOperatingTimeOverload()
    {
        var downtimeBased = _calculator.CalculateMachine(480, 48, 6.156, 4_000, 3_920);
        var operatingTimeBased = _calculator.CalculateMachineWithOperatingTime(480, 432, 6.156, 4_000, 3_920);

        Assert.Equal(downtimeBased.AvailabilityPercent, operatingTimeBased.AvailabilityPercent, 6);
        Assert.Equal(downtimeBased.PerformancePercent, operatingTimeBased.PerformancePercent, 6);
        Assert.Equal(downtimeBased.QualityPercent, operatingTimeBased.QualityPercent, 6);
        Assert.Equal(downtimeBased.OeePercent, operatingTimeBased.OeePercent, 6);
    }
}
