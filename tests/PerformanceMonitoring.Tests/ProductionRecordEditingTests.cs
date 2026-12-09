using Microsoft.Extensions.Logging.Abstractions;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

/// <summary>
/// Covers the edit path for persisted production records and the database-side
/// record counts used by the machine list.
/// </summary>
public sealed class ProductionRecordEditingTests
{
    private static readonly DateOnly ProductionDate = new(2026, 12, 1);

    [Fact]
    public async Task UpdateAsync_ReplacesValuesAndKeepsOriginalRecordedAt()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);
        await service.CreateAsync(CreateRequest("asm-01"));

        var stored = Assert.Single(await repositories.Production.GetAsync());
        var result = await service.UpdateAsync(
            stored.Id,
            CreateRequest("asm-01", totalProductionCount: 1200, goodProductionCount: 1150, rejectedProductionCount: 50));

        Assert.True(result.Succeeded);
        var updated = Assert.Single(await repositories.Production.GetAsync());
        Assert.Equal(stored.Id, updated.Id);
        Assert.Equal(1200, updated.TotalProductionCount);
        Assert.Equal(1150, updated.GoodProductionCount);
        Assert.Equal(50, updated.RejectedProductionCount);
        Assert.Equal(stored.RecordedAt, updated.RecordedAt);
        Assert.True(updated.UpdatedAt >= stored.UpdatedAt);
    }

    [Fact]
    public async Task UpdateAsync_AllowsTheRecordToKeepItsOwnMachineDateShiftSlot()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);
        await service.CreateAsync(CreateRequest("asm-01"));

        var stored = Assert.Single(await repositories.Production.GetAsync());
        var result = await service.UpdateAsync(stored.Id, CreateRequest("asm-01", operatingTimeMinutes: 420));

        Assert.True(result.Succeeded);
        var updated = Assert.Single(await repositories.Production.GetAsync());
        Assert.Equal(420, updated.OperatingTimeMinutes);
    }

    [Fact]
    public async Task UpdateAsync_RejectsASlotOwnedByAnotherRecord()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);
        await service.CreateAsync(CreateRequest("asm-01"));
        await service.CreateAsync(CreateRequest("asm-02"));

        var first = (await repositories.Production.GetAsync(machineId: "asm-01")).Single();
        var result = await service.UpdateAsync(first.Id, CreateRequest("asm-02"));

        Assert.False(result.Succeeded);
        Assert.Contains("already exists", result.Message, StringComparison.OrdinalIgnoreCase);

        var unchanged = Assert.Single(await repositories.Production.GetAsync(machineId: "asm-01"));
        Assert.Equal("asm-01", unchanged.MachineId);
    }

    [Fact]
    public async Task UpdateAsync_RejectsInvalidQuantitiesWithoutChangingTheStoredRecord()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);
        await service.CreateAsync(CreateRequest("asm-01"));

        var stored = Assert.Single(await repositories.Production.GetAsync());
        var result = await service.UpdateAsync(
            stored.Id,
            CreateRequest("asm-01", totalProductionCount: 1000, goodProductionCount: 1000, rejectedProductionCount: 40));

        Assert.False(result.Succeeded);
        Assert.Contains("RejectedProductionCount", result.Errors.Keys);

        var unchanged = Assert.Single(await repositories.Production.GetAsync());
        Assert.Equal(950, unchanged.GoodProductionCount);
    }

    [Fact]
    public async Task UpdateAsync_WhenRecordNoLongerExists_ReturnsFailure()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);

        var result = await service.UpdateAsync("missing-record", CreateRequest("asm-01"));

        Assert.False(result.Succeeded);
        Assert.Contains("could not be found", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsThePersistedRecord()
    {
        var repositories = TestStoreFactory.Create();
        var entryService = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);
        await entryService.CreateAsync(CreateRequest("asm-01"));

        var stored = Assert.Single(await repositories.Production.GetAsync());
        var loaded = await entryService.GetByIdAsync(stored.Id);

        Assert.NotNull(loaded);
        Assert.Equal(stored.Id, loaded!.Id);
        Assert.Null(await entryService.GetByIdAsync("not-a-record"));
    }

    [Fact]
    public async Task GetRecordCountsAsync_CountsProductionAndDowntimeRecordsForOneMachine()
    {
        var repositories = TestStoreFactory.Create();
        var productionService = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);
        var machineService = new MachineService(
            repositories.Machines,
            repositories.Production,
            repositories.Downtime,
            NullLogger<MachineService>.Instance);

        await productionService.CreateAsync(CreateRequest("asm-01"));
        await productionService.CreateAsync(CreateRequest("asm-02"));
        repositories.Store.AddDowntimeRecord(CreateDowntimeRecord("asm-01"));

        var counts = await machineService.GetRecordCountsAsync("asm-01");

        Assert.Equal(1, counts.ProductionCount);
        Assert.Equal(1, counts.DowntimeCount);
    }

    private static ProductionEntryService CreateService(
        PerformanceMonitoring.Repositories.Interfaces.IProductionRecordRepository production,
        PerformanceMonitoring.Repositories.Interfaces.IMachineRepository machines,
        PerformanceMonitoring.Repositories.Interfaces.IShiftRepository shifts) =>
        new(production, machines, shifts, NullLogger<ProductionEntryService>.Instance);

    private static ProductionRecordRequest CreateRequest(
        string machineId,
        int plannedProductionTimeMinutes = 480,
        int operatingTimeMinutes = 400,
        double idealCycleTimeSeconds = 0.4,
        int totalProductionCount = 1000,
        int goodProductionCount = 950,
        int rejectedProductionCount = 50) => new()
        {
            MachineId = machineId,
            ProductionDate = ProductionDate,
            ShiftId = "A",
            PlannedProductionTimeMinutes = plannedProductionTimeMinutes,
            OperatingTimeMinutes = operatingTimeMinutes,
            IdealCycleTimeSeconds = idealCycleTimeSeconds,
            TotalProductionCount = totalProductionCount,
            GoodProductionCount = goodProductionCount,
            RejectedProductionCount = rejectedProductionCount
        };

    private static DowntimeRecord CreateDowntimeRecord(string machineId) => new()
    {
        Id = $"dt-{machineId}",
        MachineId = machineId,
        ShiftId = "A",
        ProductionDate = ProductionDate,
        StartTime = new TimeOnly(8, 0),
        EndTime = new TimeOnly(8, 30),
        OccurredAt = new DateTimeOffset(2026, 12, 1, 8, 0, 0, TimeSpan.FromHours(2)),
        Category = DowntimeCategory.MachineBreakdown,
        DurationMinutes = 30,
        RecordedAt = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(2))
    };
}
