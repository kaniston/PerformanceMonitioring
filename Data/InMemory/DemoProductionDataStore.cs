using PerformanceMonitoring.Data.Seed;
using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Data.InMemory;

/// <summary>
/// Process-local data store used by the automated tests and by the deterministic
/// sample provider. The running application persists real records through the Neon
/// repositories; this store is never registered in <c>Program.cs</c> and its contents
/// are lost when the process exits.
/// </summary>
public sealed class DemoProductionDataStore
{
    private readonly object _sync = new();
    private readonly List<Machine> _machines;
    private readonly List<Shift> _shifts;
    private readonly List<ProductionRecord> _productionRecords = [];
    private readonly List<DowntimeRecord> _downtimeRecords = [];

    public DemoProductionDataStore()
    {
        _machines = DemoMasterData.CreateMachines().ToList();
        _shifts = DemoMasterData.CreateShifts().ToList();
    }

    public IReadOnlyList<Machine> GetMachines()
    {
        lock (_sync)
        {
            return _machines.ToList();
        }
    }

    public Machine? FindMachine(string id)
    {
        lock (_sync)
        {
            return _machines.FirstOrDefault(machine =>
                string.Equals(machine.Id, id, StringComparison.OrdinalIgnoreCase));
        }
    }

    public Machine? FindMachineByCode(string code)
    {
        lock (_sync)
        {
            return _machines.FirstOrDefault(machine =>
                string.Equals(machine.MachineCode, code, StringComparison.OrdinalIgnoreCase));
        }
    }

    public void AddMachine(Machine machine)
    {
        lock (_sync)
        {
            _machines.Add(machine);
        }
    }

    public bool ReplaceMachine(Machine machine)
    {
        lock (_sync)
        {
            var index = _machines.FindIndex(existing =>
                string.Equals(existing.Id, machine.Id, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                return false;
            }

            _machines[index] = machine;
            return true;
        }
    }

    public bool RemoveMachine(string id)
    {
        lock (_sync)
        {
            return _machines.RemoveAll(machine =>
                string.Equals(machine.Id, id, StringComparison.OrdinalIgnoreCase)) > 0;
        }
    }

    public IReadOnlyList<Shift> GetShifts()
    {
        lock (_sync)
        {
            return _shifts.ToList();
        }
    }

    public Shift? FindShift(string id)
    {
        lock (_sync)
        {
            return _shifts.FirstOrDefault(shift =>
                string.Equals(shift.Id, id, StringComparison.OrdinalIgnoreCase));
        }
    }

    public Shift? FindShiftByName(string name)
    {
        lock (_sync)
        {
            return _shifts.FirstOrDefault(shift =>
                string.Equals(shift.ShiftName, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    public IReadOnlyList<ProductionRecord> GetProductionRecords(
        DateOnly? productionDate = null,
        string? shiftId = null,
        string? machineId = null)
    {
        lock (_sync)
        {
            return _productionRecords
                .Where(record => productionDate is null || record.ProductionDate == productionDate)
                .Where(record => shiftId is null ||
                    string.Equals(record.ShiftId, shiftId, StringComparison.OrdinalIgnoreCase))
                .Where(record => machineId is null ||
                    string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(record => record.ProductionDate)
                .ThenBy(record => record.RecordedAt)
                .ToList();
        }
    }

    public IReadOnlyList<ProductionRecord> GetProductionRecordsInRange(
        DateOnly startDate,
        DateOnly endDate,
        string? shiftId = null,
        string? machineId = null)
    {
        lock (_sync)
        {
            return _productionRecords
                .Where(record => record.ProductionDate >= startDate && record.ProductionDate <= endDate)
                .Where(record => shiftId is null ||
                    string.Equals(record.ShiftId, shiftId, StringComparison.OrdinalIgnoreCase))
                .Where(record => machineId is null ||
                    string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(record => record.ProductionDate)
                .ThenBy(record => record.ShiftId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(record => record.RecordedAt)
                .ToList();
        }
    }

    public void AddProductionRecord(ProductionRecord record)
    {
        lock (_sync)
        {
            _productionRecords.Add(record);
        }
    }

    public ProductionRecord? FindProductionRecord(string id)
    {
        lock (_sync)
        {
            return _productionRecords.FirstOrDefault(record =>
                string.Equals(record.Id, id, StringComparison.OrdinalIgnoreCase));
        }
    }

    public bool ReplaceProductionRecord(ProductionRecord record)
    {
        lock (_sync)
        {
            var index = _productionRecords.FindIndex(existing =>
                string.Equals(existing.Id, record.Id, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
            {
                return false;
            }

            _productionRecords[index] = record;
            return true;
        }
    }

    public bool ProductionRecordExists(
        string machineId,
        DateOnly productionDate,
        string shiftId,
        string? excludeRecordId = null)
    {
        lock (_sync)
        {
            return _productionRecords.Any(record =>
                !string.Equals(record.Id, excludeRecordId, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase) &&
                record.ProductionDate == productionDate &&
                string.Equals(record.ShiftId, shiftId, StringComparison.OrdinalIgnoreCase));
        }
    }

    public int CountProductionRecords(string machineId)
    {
        lock (_sync)
        {
            return _productionRecords.Count(record =>
                string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase));
        }
    }

    public IReadOnlyList<DowntimeRecord> GetDowntimeRecords(
        DateOnly? productionDate = null,
        string? shiftId = null,
        string? machineId = null)
    {
        lock (_sync)
        {
            return _downtimeRecords
                .Where(record => productionDate is null || record.ProductionDate == productionDate)
                .Where(record => shiftId is null ||
                    string.Equals(record.ShiftId, shiftId, StringComparison.OrdinalIgnoreCase))
                .Where(record => machineId is null ||
                    string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(record => record.ProductionDate)
                .ThenBy(record => record.StartTime)
                .ToList();
        }
    }

    public IReadOnlyList<DowntimeRecord> GetDowntimeRecordsInRange(
        DateOnly startDate,
        DateOnly endDate,
        string? shiftId = null,
        string? machineId = null)
    {
        lock (_sync)
        {
            return _downtimeRecords
                .Where(record => record.ProductionDate >= startDate && record.ProductionDate <= endDate)
                .Where(record => shiftId is null ||
                    string.Equals(record.ShiftId, shiftId, StringComparison.OrdinalIgnoreCase))
                .Where(record => machineId is null ||
                    string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(record => record.ProductionDate)
                .ThenBy(record => record.ShiftId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(record => record.StartTime)
                .ToList();
        }
    }

    public void AddDowntimeRecord(DowntimeRecord record)
    {
        lock (_sync)
        {
            _downtimeRecords.Add(record);
        }
    }

    public bool DowntimeOverlaps(
        string machineId,
        DateOnly productionDate,
        string shiftId,
        TimeOnly startTime,
        TimeOnly endTime)
    {
        lock (_sync)
        {
            var requestedStart = ToMinuteOfDay(startTime);
            var requestedEnd = ToMinuteOfDay(endTime);
            if (requestedEnd <= requestedStart)
            {
                requestedEnd += 24 * 60;
            }

            return _downtimeRecords
                .Where(record =>
                    string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase) &&
                    record.ProductionDate == productionDate &&
                    string.Equals(record.ShiftId, shiftId, StringComparison.OrdinalIgnoreCase))
                .Any(record =>
                {
                    var existingStart = ToMinuteOfDay(record.StartTime);
                    var existingEnd = ToMinuteOfDay(record.EndTime);
                    if (existingEnd <= existingStart)
                    {
                        existingEnd += 24 * 60;
                    }

                    return requestedStart < existingEnd && existingStart < requestedEnd;
                });
        }
    }

    public int CountDowntimeRecords(string machineId)
    {
        lock (_sync)
        {
            return _downtimeRecords.Count(record =>
                string.Equals(record.MachineId, machineId, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static int ToMinuteOfDay(TimeOnly value) => value.Hour * 60 + value.Minute;
}
