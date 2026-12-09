using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class OEEServiceTests
{
    [Fact]
    public async Task GetDashboardAsync_BuildsAReconciledSampleDashboard()
    {
        var service = CreateService();

        var dashboard = await service.GetDashboardAsync();

        Assert.True(dashboard.IsSampleData);
        Assert.Equal("Shift A", dashboard.ShiftName);
        Assert.Equal("06:00 – 14:00", dashboard.ShiftWindow);
        Assert.Equal(85d, dashboard.TargetOeePercent);
        Assert.Equal(70d, dashboard.WarningOeePercent);

        var overall = dashboard.Overall;
        Assert.Equal(2_330, overall.PlannedProductionMinutes);
        Assert.Equal(345, overall.DowntimeMinutes);
        Assert.Equal(1_985, overall.OperatingTimeMinutes);
        Assert.Equal(13_605, overall.TotalProductionCount);
        Assert.Equal(13_309, overall.GoodProductionCount);
        Assert.Equal(296, overall.RejectedProductionCount);
        Assert.Equal(114_250, overall.TheoreticalProductionSeconds);
        Assert.Equal(85.1931d, overall.AvailabilityPercent, 4);
        Assert.Equal(95.9278d, overall.PerformancePercent, 4);
        Assert.Equal(97.8243d, overall.QualityPercent, 4);
        Assert.Equal(79.9458d, overall.OeePercent, 4);
        Assert.True(overall.WasPerformanceCapped);

        Assert.Equal(PerformanceRating.Warning, dashboard.Status.Rating);
        Assert.Equal("Needs attention", dashboard.Status.Label);

        Assert.Equal(8, dashboard.HourlyProduction.Count);
        Assert.Equal("06:00", dashboard.HourlyProduction[0].Label);
        Assert.Equal("13:00", dashboard.HourlyProduction[^1].Label);
        Assert.Equal(overall.TotalProductionCount, dashboard.HourlyProduction.Sum(point => point.TotalCount));
        Assert.Equal(overall.GoodProductionCount, dashboard.HourlyProduction.Sum(point => point.GoodCount));

        Assert.Equal(5, dashboard.Machines.Count);
        Assert.Equal(
            ["Assembly Line 01", "Assembly Line 02", "Welding Station 01", "Painting Station 01", "Inspection Station 01"],
            dashboard.Machines.Select(machine => machine.Machine.Name));
        Assert.Equal(overall.PlannedProductionMinutes, dashboard.Machines.Sum(machine => machine.Metrics.PlannedProductionMinutes));
        Assert.Equal(overall.DowntimeMinutes, dashboard.Machines.Sum(machine => machine.Metrics.DowntimeMinutes));
        Assert.Equal(overall.TotalProductionCount, dashboard.Machines.Sum(machine => machine.Metrics.TotalProductionCount));
        Assert.Equal(overall.GoodProductionCount, dashboard.Machines.Sum(machine => machine.Metrics.GoodProductionCount));

        Assert.Equal(7, dashboard.DowntimeCategories.Count);
        Assert.Equal(345, dashboard.DowntimeCategories.Sum(category => category.DurationMinutes));
        Assert.Equal(100d, dashboard.DowntimeCategories.Sum(category => category.ShareOfDowntimePercent), 4);
        Assert.Equal("Machine Breakdown", dashboard.TopDowntimeCategory?.DisplayName);
        Assert.Equal(158, dashboard.TopDowntimeCategory?.DurationMinutes);

        Assert.Equal(4, dashboard.PrimaryKpis.Count);
        Assert.Equal(4, dashboard.SecondaryKpis.Count);
        Assert.Equal(
            ["oee", "availability", "performance", "quality"],
            dashboard.PrimaryKpis.Select(kpi => kpi.Key));
        Assert.Equal(
            ["total-production", "good-production", "rejected-production", "downtime"],
            dashboard.SecondaryKpis.Select(kpi => kpi.Key));
        Assert.Equal(overall.OeePercent, dashboard.PrimaryKpis[0].Value, 6);
    }

    [Fact]
    public async Task GetDashboardAsync_RatesEachMachineAgainstConfiguredTargets()
    {
        var service = CreateService();

        var dashboard = await service.GetDashboardAsync();

        Assert.Collection(
            dashboard.Machines,
            machine => AssertMachine(machine, "ASM-01", 86.17d, PerformanceRating.Good, "On target"),
            machine => AssertMachine(machine, "ASM-02", 80.83d, PerformanceRating.Warning, "Attention"),
            machine => AssertMachine(machine, "WLD-01", 77.70d, PerformanceRating.Warning, "Attention"),
            machine => AssertMachine(machine, "PNT-01", 63.19d, PerformanceRating.Critical, "Critical"),
            machine => AssertMachine(machine, "INS-01", 91.35d, PerformanceRating.Good, "On target"));
    }

    [Fact]
    public void SampleDataProvider_WithUnsupportedShiftDuration_Throws()
    {
        var settings = new DashboardSettings
        {
            ShiftName = "Shift A",
            ShiftStartHour = 6,
            ShiftDurationHours = 10
        };
        var provider = new SampleDataProvider(Options.Create(settings));

        var exception = Assert.Throws<InvalidOperationException>(() => provider.GetSampleDataset());
        Assert.Contains("8-hour shift", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SampleDataProvider_UsesSelectedShiftAndProductionDate()
    {
        var settings = new DashboardSettings
        {
            ShiftName = ShiftConfiguration.ShiftA,
            ShiftStartHour = 6,
            ShiftDurationHours = 8
        };
        var provider = new SampleDataProvider(Options.Create(settings));
        var productionDate = new DateOnly(2026, 12, 1);

        var dataset = provider.GetSampleDataset(ShiftConfiguration.ShiftC, productionDate);

        Assert.Equal(new DateTime(2026, 12, 1, 22, 0, 0), dataset.ShiftStart.DateTime);
        Assert.Equal(dataset.ShiftStart.AddHours(8), dataset.ShiftEnd);
        Assert.Equal(dataset.ShiftStart, dataset.ProductionRecords.Min(record => record.RecordedAt));
        Assert.Equal(productionDate, DateOnly.FromDateTime(dataset.ShiftStart.DateTime));
    }

    private static void AssertMachine(
        MachineMetrics machine,
        string expectedCode,
        double expectedOee,
        PerformanceRating expectedRating,
        string expectedStatus)
    {
        Assert.Equal(expectedCode, machine.Machine.Code);
        Assert.Equal(expectedOee, machine.Metrics.OeePercent, 2);
        Assert.Equal(expectedRating, machine.Rating);
        Assert.Equal(expectedStatus, machine.StatusLabel);
    }

    private static OEEService CreateService()
    {
        var dashboardSettings = new DashboardSettings
        {
            PlantName = "Demo Plant 01",
            PlantSubtitle = "Fictional automotive facility",
            ShiftName = "Shift A",
            ShiftStartHour = 6,
            ShiftDurationHours = 8,
            DataSourceLabel = "In-memory sample dataset",
            IsSampleData = true
        };
        var oeeSettings = new OeeSettings();

        return new OEEService(
            new SampleDataProvider(Options.Create(dashboardSettings)),
            new OeeCalculator(),
            Options.Create(oeeSettings),
            Options.Create(dashboardSettings),
            NullLogger<OEEService>.Instance);
    }
}
