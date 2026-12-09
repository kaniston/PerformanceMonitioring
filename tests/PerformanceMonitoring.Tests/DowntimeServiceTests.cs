using Microsoft.Extensions.Logging.Abstractions;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class DowntimeServiceTests
{
    private static readonly DateOnly ProductionDate = new(2026, 12, 1);

    [Fact]
    public async Task CreateAsync_WithOvernightEvent_CalculatesDurationInsideShiftC()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);

        var result = await service.CreateAsync(CreateRequest(
            shiftId: "C",
            start: new TimeOnly(23, 0),
            end: new TimeOnly(1, 0)));

        Assert.True(result.Succeeded);
        var record = Assert.Single(await repositories.Downtime.GetAsync());
        Assert.Equal(120, record.DurationMinutes);
        Assert.Equal("C", record.ShiftId);
        Assert.Equal(23, record.OccurredAt.Hour);
    }

    [Fact]
    public async Task CreateAsync_RejectsOverlappingEventForSameMachineDateShift()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);

        var first = await service.CreateAsync(CreateRequest(
            shiftId: "A",
            start: new TimeOnly(9, 0),
            end: new TimeOnly(10, 0)));
        var overlapping = await service.CreateAsync(CreateRequest(
            shiftId: "A",
            start: new TimeOnly(9, 30),
            end: new TimeOnly(10, 30)));

        Assert.True(first.Succeeded);
        Assert.False(overlapping.Succeeded);
        Assert.Contains("StartTime", overlapping.Errors.Keys);
        Assert.Single(await repositories.Downtime.GetAsync());
    }

    [Fact]
    public async Task CreateAsync_AllowsAdjacentNonOverlappingEvents()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);

        var first = await service.CreateAsync(CreateRequest(
            shiftId: "A",
            start: new TimeOnly(9, 0),
            end: new TimeOnly(10, 0)));
        var adjacent = await service.CreateAsync(CreateRequest(
            shiftId: "A",
            start: new TimeOnly(10, 0),
            end: new TimeOnly(11, 0)));

        Assert.True(first.Succeeded);
        Assert.True(adjacent.Succeeded);
        Assert.Equal(2, (await repositories.Downtime.GetAsync()).Count);
    }

    [Fact]
    public async Task CreateAsync_RejectsEventOutsideSelectedShift()
    {
        var repositories = TestStoreFactory.Create();
        var service = CreateService(repositories);

        var result = await service.CreateAsync(CreateRequest(
            shiftId: "A",
            start: new TimeOnly(5, 0),
            end: new TimeOnly(7, 0)));

        Assert.False(result.Succeeded);
        Assert.Contains("StartTime", result.Errors.Keys);
    }

    private static DowntimeService CreateService(
        (Data.InMemory.DemoProductionDataStore Store,
            Repositories.Implementations.InMemoryMachineRepository Machines,
            Repositories.Implementations.InMemoryProductionRecordRepository Production,
            Repositories.Implementations.InMemoryDowntimeRecordRepository Downtime,
            Repositories.Implementations.InMemoryShiftRepository Shifts) repositories) =>
        new(
            repositories.Downtime,
            repositories.Machines,
            repositories.Shifts,
            NullLogger<DowntimeService>.Instance);

    private static DowntimeRecordRequest CreateRequest(
        string shiftId,
        TimeOnly start,
        TimeOnly end) => new()
    {
        MachineId = "asm-01",
        ProductionDate = ProductionDate,
        ShiftId = shiftId,
        Category = DowntimeCategory.MachineBreakdown,
        StartTime = start,
        EndTime = end,
        Reason = "Test event"
    };
}
