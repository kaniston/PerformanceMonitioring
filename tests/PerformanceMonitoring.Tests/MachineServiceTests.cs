using Microsoft.Extensions.Logging.Abstractions;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class MachineServiceTests
{
    [Fact]
    public async Task CreateAsync_WithUniqueCode_AddsMachine()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);

        var result = await service.CreateAsync(CreateRequest("TST-01"));

        Assert.True(result.Succeeded);
        var machine = await repositories.Machines.GetByCodeAsync("TST-01");
        Assert.NotNull(machine);
        Assert.True(machine!.IsActive);
    }

    [Fact]
    public async Task CreateAsync_RejectsDuplicateCodeIgnoringCase()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);

        var result = await service.CreateAsync(CreateRequest("asm-01"));

        Assert.False(result.Succeeded);
        Assert.Contains("MachineCode", result.Errors.Keys);
    }

    [Fact]
    public async Task DeleteAsync_BlocksBuiltInDemonstrationMachine()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);

        var result = await service.DeleteAsync("asm-01");

        Assert.False(result.Succeeded);
        Assert.NotNull(await repositories.Machines.GetByIdAsync("asm-01"));
    }

    [Fact]
    public async Task DeleteAsync_BlocksMachineReferencedByProductionRecord()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);
        Assert.True((await service.CreateAsync(CreateRequest("TST-02"))).Succeeded);
        var machine = await repositories.Machines.GetByCodeAsync("TST-02");

        await repositories.Production.AddAsync(new ProductionRecord
        {
            MachineId = machine!.Id,
            ProductionDate = new DateOnly(2026, 12, 1),
            ShiftId = "A",
            PlannedProductionTimeMinutes = 480,
            OperatingTimeMinutes = 400,
            TotalProductionCount = 100,
            GoodProductionCount = 90,
            RejectedProductionCount = 10,
            IdealCycleTimeSeconds = 8,
            RecordedAt = DateTimeOffset.Now
        });

        var result = await service.DeleteAsync(machine.Id);

        Assert.False(result.Succeeded);
        Assert.NotNull(await repositories.Machines.GetByIdAsync(machine.Id));
    }

    [Fact]
    public async Task DeleteAsync_RemovesUnreferencedCustomMachine()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);
        Assert.True((await service.CreateAsync(CreateRequest("TST-03"))).Succeeded);
        var machine = await repositories.Machines.GetByCodeAsync("TST-03");

        var result = await service.DeleteAsync(machine!.Id);

        Assert.True(result.Succeeded);
        Assert.Null(await repositories.Machines.GetByIdAsync(machine.Id));
    }

    [Fact]
    public async Task SetActiveAsync_TogglesMachineState()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);
        Assert.True((await service.CreateAsync(CreateRequest("TST-04"))).Succeeded);
        var machine = await repositories.Machines.GetByCodeAsync("TST-04");

        var result = await service.SetActiveAsync(machine!.Id, false);

        Assert.True(result.Succeeded);
        var updated = await repositories.Machines.GetByIdAsync(machine.Id);
        Assert.False(updated!.IsActive);
    }

    private static MachineService CreateService(
        (Data.InMemory.DemoProductionDataStore Store,
            Repositories.Implementations.InMemoryMachineRepository Machines,
            Repositories.Implementations.InMemoryProductionRecordRepository Production,
            Repositories.Implementations.InMemoryDowntimeRecordRepository Downtime,
            Repositories.Implementations.InMemoryShiftRepository Shifts) repositories) =>
        new(
            repositories.Machines,
            repositories.Production,
            repositories.Downtime,
            NullLogger<MachineService>.Instance);

    private static MachineRequest CreateRequest(string code) => new()
    {
        MachineCode = code,
        MachineName = "Test Machine",
        Department = "Test Department",
        ProductionLine = "Test Line",
        MachineType = "Testing",
        IsActive = true,
        PlannedProductionMinutes = 480,
        IdealCycleTimeSeconds = 8
    };
}
