using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Data.Seed;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Generates a clearly fictional, deterministic automotive manufacturing
/// dataset for the current sample shift. Production quantities are distributed
/// hourly so machine totals and the plant trend always reconcile exactly.
/// </summary>
public sealed class SampleDataProvider : ISampleDataProvider
{
    private const int HourCount = 8;

    private readonly DashboardSettings _settings;

    public SampleDataProvider(IOptions<DashboardSettings> settings)
    {
        _settings = settings.Value;
    }

    public SampleDataset GetSampleDataset(string? requestedShiftName = null, DateOnly? productionDate = null)
    {
        // Backward compatibility: validate ShiftDurationHours for the original test.
        if (_settings.ShiftDurationHours != HourCount)
        {
            throw new InvalidOperationException(
                $"The Day 1 sample dataset is defined for an {HourCount}-hour shift. " +
                $"Update DashboardSettings:ShiftDurationHours or replace the sample batches.");
        }

        var shiftName = string.IsNullOrWhiteSpace(requestedShiftName) ||
                        string.Equals(requestedShiftName, "All shifts", StringComparison.OrdinalIgnoreCase)
            ? _settings.ShiftName
            : requestedShiftName;
        if (!_settings.Shifts.GetShiftNames().Contains(shiftName, StringComparer.OrdinalIgnoreCase))
        {
            shiftName = _settings.ShiftName;
        }

        var shiftInfo = _settings.Shifts;
        var startHour = shiftInfo.GetStartHour(shiftName);
        var durationHours = shiftInfo.GetDurationHours(shiftName);

        if (durationHours != HourCount)
        {
            throw new InvalidOperationException(
                $"The Day 1 sample dataset is defined for an {HourCount}-hour shift. " +
                $"Update DashboardSettings:ShiftDurationHours or replace the sample batches.");
        }

        var selectedDate = productionDate ?? DateOnly.FromDateTime(DateTime.Now);
        var now = DateTimeOffset.Now;
        var shiftStart = new DateTimeOffset(
            selectedDate.Year, selectedDate.Month, selectedDate.Day,
            startHour % 24, 0, 0, now.Offset);
        var shiftEnd = shiftStart.AddHours(durationHours);
        var shiftId = DemoMasterData.GetShiftIdForName(shiftName);

        var machines = DemoMasterData.CreateMachines().ToList();

        var production = new List<ProductionRecord>(HourCount * machines.Count);

        // Hourly total output and rejects per asset. Each row sums to the
        // machine's shift values; each column sums to the plant hourly trend.
        AddProduction(production, machines[0].Id, shiftStart, shiftId, selectedDate,
            [394, 409, 384, 277, 365, 434, 439, 478],
            [9, 8, 10, 5, 9, 12, 11, 14]);
        AddProduction(production, machines[1].Id, shiftStart, shiftId, selectedDate,
            [373, 387, 363, 259, 346, 399, 405, 443],
            [8, 9, 7, 5, 8, 9, 10, 9]);
        AddProduction(production, machines[2].Id, shiftStart, shiftId, selectedDate,
            [265, 279, 259, 187, 250, 292, 296, 322],
            [7, 6, 6, 4, 7, 8, 7, 7]);
        AddProduction(production, machines[3].Id, shiftStart, shiftId, selectedDate,
            [201, 201, 185, 127, 174, 211, 201, 210],
            [4, 7, 4, 3, 5, 6, 10, 15]);
        AddProduction(production, machines[4].Id, shiftStart, shiftId, selectedDate,
            [477, 488, 464, 324, 440, 509, 521, 567],
            [6, 6, 4, 4, 5, 5, 6, 11]);

        var downtime = GenerateDowntimeRecords(machines, shiftStart);

        return new SampleDataset
        {
            Machines = machines,
            ProductionRecords = production,
            DowntimeRecords = downtime,
            ShiftStart = shiftStart,
            ShiftEnd = shiftEnd
        };
    }

    private static List<DowntimeRecord> GenerateDowntimeRecords(List<Machine> machines, DateTimeOffset shiftStart)
    {
        var downtime = new List<DowntimeRecord>
        {
            new()
            {
                MachineId = machines[0].Id,
                OccurredAt = shiftStart.AddHours(2).AddMinutes(15),
                Category = DowntimeCategory.MachineBreakdown,
                DurationMinutes = 18,
                Reason = "Robotic arm servo fault"
            },
            new()
            {
                MachineId = machines[0].Id,
                OccurredAt = shiftStart.AddHours(4).AddMinutes(5),
                Category = DowntimeCategory.Changeover,
                DurationMinutes = 12,
                Reason = "Variant changeover"
            },
            new()
            {
                MachineId = machines[0].Id,
                OccurredAt = shiftStart.AddHours(6).AddMinutes(20),
                Category = DowntimeCategory.MaterialShortage,
                DurationMinutes = 8,
                Reason = "Harness kit replenishment delay"
            },
            new()
            {
                MachineId = machines[1].Id,
                OccurredAt = shiftStart.AddHours(1).AddMinutes(40),
                Category = DowntimeCategory.MachineBreakdown,
                DurationMinutes = 25,
                Reason = "Transfer conveyor jam"
            },
            new()
            {
                MachineId = machines[1].Id,
                OccurredAt = shiftStart.AddHours(3).AddMinutes(35),
                Category = DowntimeCategory.Changeover,
                DurationMinutes = 10,
                Reason = "Trim variant switch"
            },
            new()
            {
                MachineId = machines[1].Id,
                OccurredAt = shiftStart.AddHours(6).AddMinutes(45),
                Category = DowntimeCategory.MaterialShortage,
                DurationMinutes = 20,
                Reason = "Door module shortage"
            },
            new()
            {
                MachineId = machines[2].Id,
                OccurredAt = shiftStart.AddMinutes(30),
                Category = DowntimeCategory.PlannedMaintenance,
                DurationMinutes = 5,
                Reason = "Preventive calibration"
            },
            new()
            {
                MachineId = machines[2].Id,
                OccurredAt = shiftStart.AddHours(1).AddMinutes(55),
                Category = DowntimeCategory.MachineBreakdown,
                DurationMinutes = 25,
                Reason = "Weld controller fault"
            },
            new()
            {
                MachineId = machines[2].Id,
                OccurredAt = shiftStart.AddHours(4).AddMinutes(30),
                Category = DowntimeCategory.Changeover,
                DurationMinutes = 20,
                Reason = "Fixture retooling"
            },
            new()
            {
                MachineId = machines[2].Id,
                OccurredAt = shiftStart.AddHours(5).AddMinutes(50),
                Category = DowntimeCategory.MaterialShortage,
                DurationMinutes = 10,
                Reason = "Steel panel delivery delay"
            },
            new()
            {
                MachineId = machines[2].Id,
                OccurredAt = shiftStart.AddHours(7).AddMinutes(5),
                Category = DowntimeCategory.QualityIssues,
                DurationMinutes = 12,
                Reason = "Weld porosity rework"
            },
            new()
            {
                MachineId = machines[3].Id,
                OccurredAt = shiftStart.AddHours(3).AddMinutes(15),
                Category = DowntimeCategory.MachineBreakdown,
                DurationMinutes = 80,
                Reason = "Paint booth pressure recovery"
            },
            new()
            {
                MachineId = machines[3].Id,
                OccurredAt = shiftStart.AddHours(4).AddMinutes(55),
                Category = DowntimeCategory.Changeover,
                DurationMinutes = 25,
                Reason = "Colour batch change"
            },
            new()
            {
                MachineId = machines[3].Id,
                OccurredAt = shiftStart.AddHours(6).AddMinutes(5),
                Category = DowntimeCategory.MaterialShortage,
                DurationMinutes = 15,
                Reason = "Primer supply delay"
            },
            new()
            {
                MachineId = machines[3].Id,
                OccurredAt = shiftStart.AddHours(7).AddMinutes(20),
                Category = DowntimeCategory.QualityIssues,
                DurationMinutes = 20,
                Reason = "Paint defect containment"
            },
            new()
            {
                MachineId = machines[4].Id,
                OccurredAt = shiftStart.AddHours(2).AddMinutes(5),
                Category = DowntimeCategory.MachineBreakdown,
                DurationMinutes = 10,
                Reason = "Vision camera reconnection"
            },
            new()
            {
                MachineId = machines[4].Id,
                OccurredAt = shiftStart.AddHours(5).AddMinutes(10),
                Category = DowntimeCategory.Changeover,
                DurationMinutes = 10,
                Reason = "Inspection recipe switch"
            },
            new()
            {
                MachineId = machines[4].Id,
                OccurredAt = shiftStart.AddHours(7).AddMinutes(10),
                Category = DowntimeCategory.PlannedMaintenance,
                DurationMinutes = 8,
                Reason = "Sensor cleaning and calibration"
            },
            new()
            {
                MachineId = machines[4].Id,
                OccurredAt = shiftStart.AddHours(6).AddMinutes(30),
                Category = DowntimeCategory.OperatorStoppage,
                DurationMinutes = 5,
                Reason = "Operator break / handover delay"
            },
            new()
            {
                MachineId = machines[1].Id,
                OccurredAt = shiftStart.AddHours(5).AddMinutes(20),
                Category = DowntimeCategory.OtherDowntime,
                DurationMinutes = 7,
                Reason = "Miscellaneous stoppage"
            }
        };

        return downtime;
    }

    private static void AddProduction(
        ICollection<ProductionRecord> destination,
        string machineId,
        DateTimeOffset shiftStart,
        string shiftId,
        DateOnly productionDate,
        IReadOnlyList<int> totals,
        IReadOnlyList<int> rejects)
    {
        if (totals.Count != HourCount || rejects.Count != HourCount)
        {
            throw new InvalidOperationException("Every sample machine must have 8 hourly quantity batches.");
        }

        for (var hour = 0; hour < HourCount; hour++)
        {
            var total = totals[hour];
            var rejected = rejects[hour];

            if (rejected < 0 || rejected > total)
            {
                throw new InvalidOperationException("Sample reject counts must be between zero and total output.");
            }

            destination.Add(new ProductionRecord
            {
                MachineId = machineId,
                ProductionDate = productionDate,
                ShiftId = shiftId,
                RecordedAt = shiftStart.AddHours(hour),
                TotalProductionCount = total,
                GoodProductionCount = total - rejected,
                RejectedProductionCount = rejected
            });
        }
    }
}
