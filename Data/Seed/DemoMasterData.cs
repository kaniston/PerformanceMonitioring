using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Data.Seed;

/// <summary>
/// Deterministic demonstration master data. These are fictional assets and shifts,
/// not official company master data. A database-backed implementation can replace
/// this seed without changing the OEE business logic or views.
/// </summary>
public static class DemoMasterData
{
    public const string ShiftAId = "A";
    public const string ShiftBId = "B";
    public const string ShiftCId = "C";

    private static readonly DateTimeOffset SeedTimestamp =
        new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static IReadOnlyList<Shift> CreateShifts() =>
    [
        new()
        {
            Id = ShiftAId,
            ShiftCode = "SHIFT-A",
            ShiftName = "Shift A",
            StartTime = new TimeOnly(6, 0),
            EndTime = new TimeOnly(14, 0),
            IsActive = true
        },
        new()
        {
            Id = ShiftBId,
            ShiftCode = "SHIFT-B",
            ShiftName = "Shift B",
            StartTime = new TimeOnly(14, 0),
            EndTime = new TimeOnly(22, 0),
            IsActive = true
        },
        new()
        {
            Id = ShiftCId,
            ShiftCode = "SHIFT-C",
            ShiftName = "Shift C",
            StartTime = new TimeOnly(22, 0),
            EndTime = new TimeOnly(6, 0),
            IsActive = true
        }
    ];

    public static IReadOnlyList<Machine> CreateMachines() =>
    [
        new()
        {
            Id = "asm-01",
            MachineCode = "ASM-01",
            MachineName = "Assembly Line 01",
            Department = "Final Assembly",
            ProductionLine = "Final Assembly Line",
            MachineType = "Assembly",
            IsActive = true,
            CreatedAt = SeedTimestamp,
            UpdatedAt = SeedTimestamp,
            PlannedProductionMinutes = 480,
            IdealCycleTimeSeconds = 8.0
        },
        new()
        {
            Id = "asm-02",
            MachineCode = "ASM-02",
            MachineName = "Assembly Line 02",
            Department = "Final Assembly",
            ProductionLine = "Final Assembly Line",
            MachineType = "Assembly",
            IsActive = true,
            CreatedAt = SeedTimestamp,
            UpdatedAt = SeedTimestamp,
            PlannedProductionMinutes = 480,
            IdealCycleTimeSeconds = 8.0
        },
        new()
        {
            Id = "wld-01",
            MachineCode = "WLD-01",
            MachineName = "Welding Station 01",
            Department = "Body Shop",
            ProductionLine = "Body Shop Line",
            MachineType = "Welding",
            IsActive = true,
            CreatedAt = SeedTimestamp,
            UpdatedAt = SeedTimestamp,
            PlannedProductionMinutes = 450,
            IdealCycleTimeSeconds = 10.0
        },
        new()
        {
            Id = "pnt-01",
            MachineCode = "PNT-01",
            MachineName = "Painting Station 01",
            Department = "Paint Shop",
            ProductionLine = "Paint Line",
            MachineType = "Paint",
            IsActive = true,
            CreatedAt = SeedTimestamp,
            UpdatedAt = SeedTimestamp,
            PlannedProductionMinutes = 480,
            IdealCycleTimeSeconds = 12.5
        },
        new()
        {
            Id = "ins-01",
            MachineCode = "INS-01",
            MachineName = "Inspection Station 01",
            Department = "Quality Gate",
            ProductionLine = "Final Inspection Line",
            MachineType = "Inspection",
            IsActive = true,
            CreatedAt = SeedTimestamp,
            UpdatedAt = SeedTimestamp,
            PlannedProductionMinutes = 440,
            IdealCycleTimeSeconds = 6.5
        }
    ];

    public static bool IsSeedMachine(string machineId) =>
        CreateMachines().Any(machine => string.Equals(machine.Id, machineId, StringComparison.OrdinalIgnoreCase));

    public static string GetShiftIdForName(string? shiftName)
    {
        if (string.Equals(shiftName, "Shift B", StringComparison.OrdinalIgnoreCase))
        {
            return ShiftBId;
        }

        if (string.Equals(shiftName, "Shift C", StringComparison.OrdinalIgnoreCase))
        {
            return ShiftCId;
        }

        return ShiftAId;
    }
}
