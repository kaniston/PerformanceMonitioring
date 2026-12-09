using Microsoft.Extensions.Logging.Abstractions;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class ProductionEntryServiceTests
{
    private static readonly DateOnly ProductionDate = new(2026, 12, 1);

    [Fact]
    public async Task CreateAsync_WithValidRecord_StoresValidatedRecord()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);

        var result = await service.CreateAsync(CreateRequest());

        Assert.True(result.Succeeded);
        var records = await repositories.Production.GetAsync();
        var record = Assert.Single(records);
        Assert.Equal("asm-01", record.MachineId);
        Assert.Equal("A", record.ShiftId);
        Assert.Equal(400, record.OperatingTimeMinutes);
        Assert.Equal(950, record.GoodProductionCount);
    }

    [Fact]
    public async Task CreateAsync_RejectsDuplicateMachineDateShift()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);

        var first = await service.CreateAsync(CreateRequest());
        var second = await service.CreateAsync(CreateRequest());

        Assert.True(first.Succeeded);
        Assert.False(second.Succeeded);
        Assert.Contains("already exists", second.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Single(await repositories.Production.GetAsync());
    }

    [Fact]
    public async Task CreateAsync_RejectsInconsistentCountsWithoutStoring()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);

        var result = await service.CreateAsync(CreateRequest(rejectedProductionCount: 25));

        Assert.False(result.Succeeded);
        Assert.Contains("RejectedProductionCount", result.Errors.Keys);
        Assert.Empty(await repositories.Production.GetAsync());
    }

    [Fact]
    public async Task CreateAsync_RejectsOperatingTimeAbovePlannedTime()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);

        var result = await service.CreateAsync(CreateRequest(operatingTimeMinutes: 481));

        Assert.False(result.Succeeded);
        Assert.Contains("OperatingTimeMinutes", result.Errors.Keys);
        Assert.Empty(await repositories.Production.GetAsync());
    }

    [Fact]
    public async Task CreateAsync_RejectsFutureProductionDate()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories.Production, repositories.Machines, repositories.Shifts);

        var result = await service.CreateAsync(CreateRequest(
            productionDate: DateOnly.FromDateTime(DateTime.Today).AddDays(1)));

        Assert.False(result.Succeeded);
        Assert.Contains("ProductionDate", result.Errors.Keys);
    }

    private static ProductionEntryService CreateService(
        Repositories.Interfaces.IProductionRecordRepository production,
        Repositories.Interfaces.IMachineRepository machines,
        Repositories.Interfaces.IShiftRepository shifts) =>
        new(production, machines, shifts, NullLogger<ProductionEntryService>.Instance);

    private static ProductionRecordRequest CreateRequest(
        DateOnly? productionDate = null,
        int operatingTimeMinutes = 400,
        int rejectedProductionCount = 50) => new()
    {
        MachineId = "asm-01",
        ProductionDate = productionDate ?? ProductionDate,
        ShiftId = "A",
        PlannedProductionTimeMinutes = 480,
        OperatingTimeMinutes = operatingTimeMinutes,
        IdealCycleTimeSeconds = 8,
        TotalProductionCount = 1_000,
        GoodProductionCount = 950,
        RejectedProductionCount = rejectedProductionCount
    };
}
