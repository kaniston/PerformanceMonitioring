using PerformanceMonitoring.Data.Seed;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services.Validation;

namespace PerformanceMonitoring.Tests;

public sealed class ProductionDataValidatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 7);
    private static readonly DateOnly ProductionDate = new(2026, 12, 1);

    private static Machine Machine => DemoMasterData.CreateMachines()[0];
    private static Shift ShiftA => DemoMasterData.CreateShifts().Single(shift => shift.Id == "A");
    private static Shift ShiftC => DemoMasterData.CreateShifts().Single(shift => shift.Id == "C");

    [Fact]
    public void ValidateProductionRecord_WithConsistentValues_IsValid()
    {
        var result = ProductionDataValidator.ValidateProductionRecord(
            Machine, ShiftA, ProductionDate,
            plannedProductionMinutes: 480,
            operatingTimeMinutes: 400,
            idealCycleTimeSeconds: 8,
            totalProductionCount: 3_000,
            goodProductionCount: 2_900,
            rejectedProductionCount: 100,
            today: Today);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ValidateProductionRecord_RejectsGoodCountAboveTotal()
    {
        var result = ProductionDataValidator.ValidateProductionRecord(
            Machine, ShiftA, ProductionDate, 480, 400, 8, 100, 101, 0, Today);

        Assert.False(result.IsValid);
        Assert.Contains("GoodProductionCount", result.ToDictionary().Keys);
    }

    [Fact]
    public void ValidateProductionRecord_RejectsInconsistentQuantities()
    {
        var result = ProductionDataValidator.ValidateProductionRecord(
            Machine, ShiftA, ProductionDate, 480, 400, 8, 100, 90, 5, Today);

        Assert.False(result.IsValid);
        Assert.Contains("RejectedProductionCount", result.ToDictionary().Keys);
    }

    [Fact]
    public void ValidateProductionRecord_RejectsOperatingTimeAbovePlannedTime()
    {
        var result = ProductionDataValidator.ValidateProductionRecord(
            Machine, ShiftA, ProductionDate, 480, 481, 8, 100, 90, 10, Today);

        Assert.False(result.IsValid);
        Assert.Contains("OperatingTimeMinutes", result.ToDictionary().Keys);
    }

    [Fact]
    public void ValidateProductionRecord_RejectsNegativeOperatingTime()
    {
        var result = ProductionDataValidator.ValidateProductionRecord(
            Machine, ShiftA, ProductionDate, 480, -1, 8, 100, 90, 10, Today);

        Assert.False(result.IsValid);
        Assert.Contains("OperatingTimeMinutes", result.ToDictionary().Keys);
    }

    [Fact]
    public void ValidateProductionRecord_RejectsNonPositiveIdealCycleTime()
    {
        var result = ProductionDataValidator.ValidateProductionRecord(
            Machine, ShiftA, ProductionDate, 480, 400, 0, 100, 90, 10, Today);

        Assert.False(result.IsValid);
        Assert.Contains("IdealCycleTimeSeconds", result.ToDictionary().Keys);
    }

    [Fact]
    public void ValidateProductionRecord_RejectsFutureProductionDate()
    {
        var result = ProductionDataValidator.ValidateProductionRecord(
            Machine, ShiftA, Today.AddDays(1), 480, 400, 8, 100, 90, 10, Today);

        Assert.False(result.IsValid);
        Assert.Contains("ProductionDate", result.ToDictionary().Keys);
    }

    [Fact]
    public void ValidateProductionRecord_RejectsMissingMachineAndShift()
    {
        var result = ProductionDataValidator.ValidateProductionRecord(
            machine: null,
            shift: null,
            ProductionDate,
            480, 400, 8, 100, 90, 10, Today);

        Assert.False(result.IsValid);
        var errors = result.ToDictionary();
        Assert.Contains("MachineId", errors.Keys);
        Assert.Contains("ShiftId", errors.Keys);
    }

    [Fact]
    public void ValidateProductionRecord_RejectsInactiveMachine()
    {
        var inactive = new Machine
        {
            Id = "mch-inactive",
            MachineCode = "INA-01",
            MachineName = "Inactive Asset",
            Department = "Test",
            ProductionLine = "Test line",
            MachineType = "Test",
            IsActive = false,
            PlannedProductionMinutes = 480,
            IdealCycleTimeSeconds = 8
        };

        var result = ProductionDataValidator.ValidateProductionRecord(
            inactive, ShiftA, ProductionDate, 480, 400, 8, 100, 90, 10, Today);

        Assert.False(result.IsValid);
        Assert.Contains("MachineId", result.ToDictionary().Keys);
    }

    [Theory]
    [InlineData("23:00", "01:00", 120)]
    [InlineData("22:00", "06:00", 480)]
    [InlineData("01:00", "02:30", 90)]
    public void CalculateDurationMinutes_HandlesOvernightRanges(string start, string end, int expected)
    {
        var duration = ProductionDataValidator.CalculateDurationMinutes(
            TimeOnly.Parse(start),
            TimeOnly.Parse(end));

        Assert.Equal(expected, duration);
    }

    [Fact]
    public void CalculateDurationMinutes_ReturnsZeroForEqualTimes()
    {
        var duration = ProductionDataValidator.CalculateDurationMinutes(
            new TimeOnly(6, 0),
            new TimeOnly(6, 0));

        Assert.Equal(0, duration);
    }

    [Fact]
    public void ValidateDowntimeRecord_AcceptsOvernightEventInsideShiftC()
    {
        var result = ProductionDataValidator.ValidateDowntimeRecord(
            Machine,
            ShiftC,
            ProductionDate,
            new TimeOnly(23, 0),
            new TimeOnly(1, 0),
            Today,
            out var duration);

        Assert.True(result.IsValid);
        Assert.Equal(120, duration);
    }

    [Fact]
    public void ValidateDowntimeRecord_RejectsEventOutsideSelectedShift()
    {
        var result = ProductionDataValidator.ValidateDowntimeRecord(
            Machine,
            ShiftC,
            ProductionDate,
            new TimeOnly(21, 0),
            new TimeOnly(22, 30),
            Today,
            out _);

        Assert.False(result.IsValid);
        Assert.Contains("StartTime", result.ToDictionary().Keys);
    }

    [Fact]
    public void ValidateDowntimeRecord_RejectsOvernightEventThatOverrunsShiftEnd()
    {
        var result = ProductionDataValidator.ValidateDowntimeRecord(
            Machine,
            ShiftC,
            ProductionDate,
            new TimeOnly(5, 0),
            new TimeOnly(7, 0),
            Today,
            out _);

        Assert.False(result.IsValid);
        Assert.Contains("StartTime", result.ToDictionary().Keys);
    }

    [Fact]
    public void ValidateDowntimeRecord_RejectsEqualStartAndEndTimes()
    {
        var result = ProductionDataValidator.ValidateDowntimeRecord(
            Machine,
            ShiftA,
            ProductionDate,
            new TimeOnly(9, 0),
            new TimeOnly(9, 0),
            Today,
            out var duration);

        Assert.False(result.IsValid);
        Assert.Equal(0, duration);
        Assert.Contains("EndTime", result.ToDictionary().Keys);
    }
}
