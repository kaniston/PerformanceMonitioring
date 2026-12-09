using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class RepositoryBackedSampleDataProviderTests
{
    private static readonly DateOnly ProductionDate = new(2026, 12, 1);

    [Fact]
    public void GetSampleDataset_WithNoEnteredRecords_ReturnsDeterministicSampleData()
    {
        var provider = CreateProvider(out _);

        var dataset = provider.GetSampleDataset("Shift A", ProductionDate);

        Assert.False(dataset.UsesEnteredRecords);
        Assert.Null(dataset.DataSourceLabel);
        Assert.Equal(5, dataset.Machines.Count);
        Assert.Equal(8 * 5, dataset.ProductionRecords.Count);
    }

    [Fact]
    public void GetSampleDataset_WithEnteredRecords_UsesOnlyEnteredRecords()
    {
        var provider = CreateProvider(out var repositories);
        AddProductionRecord(repositories.Production, "asm-01", "A", ProductionDate);

        var dataset = provider.GetSampleDataset("Shift A", ProductionDate);

        Assert.True(dataset.UsesEnteredRecords);
        Assert.Equal("In-memory demonstration records (session only)", dataset.DataSourceLabel);
        var machine = Assert.Single(dataset.Machines);
        Assert.Equal("asm-01", machine.Id);
        var record = Assert.Single(dataset.ProductionRecords);
        Assert.Equal(480, record.PlannedProductionTimeMinutes);
    }

    [Fact]
    public void GetSampleDataset_ForShiftC_ProducesNextDayShiftEnd()
    {
        var provider = CreateProvider(out var repositories);
        AddProductionRecord(repositories.Production, "asm-01", "C", ProductionDate);

        var dataset = provider.GetSampleDataset("Shift C", ProductionDate);

        Assert.True(dataset.UsesEnteredRecords);
        Assert.Equal(new DateTime(2026, 12, 1, 22, 0, 0), dataset.ShiftStart.DateTime);
        Assert.Equal(new DateTime(2026, 12, 2, 6, 0, 0), dataset.ShiftEnd.DateTime);
    }

    [Fact]
    public void GetSampleDataset_ForAllShifts_FallsBackToSampleData()
    {
        var provider = CreateProvider(out var repositories);
        AddProductionRecord(repositories.Production, "asm-01", "A", ProductionDate);

        var dataset = provider.GetSampleDataset("All shifts", ProductionDate);

        Assert.False(dataset.UsesEnteredRecords);
        Assert.Equal(5, dataset.Machines.Count);
    }

    [Fact]
    public async Task OEEService_UsesExplicitOperatingTimeForEnteredRecords()
    {
        var provider = CreateProvider(out var repositories);
        AddProductionRecord(repositories.Production, "asm-01", "A", ProductionDate);

        var dashboardSettings = CreateDashboardSettings();
        var service = new OEEService(
            provider,
            new OeeCalculator(),
            Options.Create(new OeeSettings()),
            Options.Create(dashboardSettings),
            NullLogger<OEEService>.Instance);

        var dashboard = await service.GetDashboardAsync("Shift A", ProductionDate);

        Assert.True(dashboard.UsesEnteredRecords);
        Assert.False(dashboard.IsSampleData);
        Assert.Equal("In-memory demonstration records (session only)", dashboard.DataSourceLabel);

        var machine = Assert.Single(dashboard.Machines);
        Assert.Equal(480, machine.Metrics.PlannedProductionMinutes);
        Assert.Equal(400, machine.Metrics.OperatingTimeMinutes);
        Assert.Equal(80, machine.Metrics.DowntimeMinutes);
        Assert.Equal(83.3333d, machine.Metrics.AvailabilityPercent, 4);
    }

    private static RepositoryBackedSampleDataProvider CreateProvider(
        out (
            Data.InMemory.DemoProductionDataStore Store,
            Repositories.Implementations.InMemoryMachineRepository Machines,
            Repositories.Implementations.InMemoryProductionRecordRepository Production,
            Repositories.Implementations.InMemoryDowntimeRecordRepository Downtime,
            Repositories.Implementations.InMemoryShiftRepository Shifts) repositories)
    {
        repositories = TestStoreFactory.Create();
        var dashboardSettings = CreateDashboardSettings();

        return new RepositoryBackedSampleDataProvider(
            new SampleDataProvider(Options.Create(dashboardSettings)),
            repositories.Machines,
            repositories.Production,
            repositories.Downtime,
            repositories.Shifts,
            NullLogger<RepositoryBackedSampleDataProvider>.Instance);
    }

    private static DashboardSettings CreateDashboardSettings() => new()
    {
        PlantName = "Demo Plant 01",
        PlantSubtitle = "Fictional automotive facility",
        ShiftName = "Shift A",
        ShiftStartHour = 6,
        ShiftDurationHours = 8,
        DataSourceLabel = "In-memory sample dataset",
        IsSampleData = true
    };

    private static void AddProductionRecord(
        Repositories.Interfaces.IProductionRecordRepository production,
        string machineId,
        string shiftId,
        DateOnly productionDate)
    {
        var start = productionDate.ToDateTime(new TimeOnly(6, 0));
        production.AddAsync(new ProductionRecord
        {
            MachineId = machineId,
            ProductionDate = productionDate,
            ShiftId = shiftId,
            PlannedProductionTimeMinutes = 480,
            OperatingTimeMinutes = 400,
            IdealCycleTimeSeconds = 8,
            TotalProductionCount = 1_000,
            GoodProductionCount = 950,
            RejectedProductionCount = 50,
            RecordedAt = new DateTimeOffset(start, TimeZoneInfo.Local.GetUtcOffset(start))
        }).GetAwaiter().GetResult();
    }
}
