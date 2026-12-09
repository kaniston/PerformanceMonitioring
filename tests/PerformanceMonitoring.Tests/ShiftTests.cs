using PerformanceMonitoring.Data.Seed;
using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Tests;

public sealed class ShiftTests
{
    [Fact]
    public void ShiftA_IsDaytimeEightHourShift()
    {
        var shift = DemoMasterData.CreateShifts().Single(item => item.Id == "A");

        Assert.False(shift.IsOvernight);
        Assert.Equal(8, shift.DurationHours);
        Assert.Equal("06:00 – 14:00", shift.Window);
    }

    [Fact]
    public void ShiftC_IsOvernightAndReportsEightHours()
    {
        var shift = DemoMasterData.CreateShifts().Single(item => item.Id == "C");

        Assert.True(shift.IsOvernight);
        Assert.Equal(8, shift.DurationHours);
        Assert.Equal("22:00 – 06:00", shift.Window);
    }

    [Fact]
    public void DemoMasterData_ContainsFiveActiveFictionalMachines()
    {
        var machines = DemoMasterData.CreateMachines();

        Assert.Equal(5, machines.Count);
        Assert.All(machines, machine => Assert.True(machine.IsActive));
        Assert.Equal(
            machines.Count,
            machines.Select(machine => machine.MachineCode).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }
}
