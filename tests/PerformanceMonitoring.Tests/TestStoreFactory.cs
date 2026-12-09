using PerformanceMonitoring.Data.InMemory;
using PerformanceMonitoring.Repositories.Implementations;

namespace PerformanceMonitoring.Tests;

/// <summary>Builds an isolated in-memory store and its repository adapters for tests.</summary>
internal static class TestStoreFactory
{
    public static (
        DemoProductionDataStore Store,
        InMemoryMachineRepository Machines,
        InMemoryProductionRecordRepository Production,
        InMemoryDowntimeRecordRepository Downtime,
        InMemoryShiftRepository Shifts) Create()
    {
        var store = new DemoProductionDataStore();

        return (
            store,
            new InMemoryMachineRepository(store),
            new InMemoryProductionRecordRepository(store),
            new InMemoryDowntimeRecordRepository(store),
            new InMemoryShiftRepository(store));
    }
}
