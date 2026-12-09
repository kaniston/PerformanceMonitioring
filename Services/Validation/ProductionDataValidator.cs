using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services.Validation;

/// <summary>
/// Central, framework-independent validation for production data. Client-side
/// attributes are a convenience; these checks are the authoritative guard used
/// before any record can reach the repository or the OEE calculator.
/// </summary>
public static class ProductionDataValidator
{
    public static InputValidationResult ValidateProductionRecord(
        Machine? machine,
        Shift? shift,
        DateOnly productionDate,
        int plannedProductionMinutes,
        int operatingTimeMinutes,
        double idealCycleTimeSeconds,
        int totalProductionCount,
        int goodProductionCount,
        int rejectedProductionCount,
        DateOnly today)
    {
        var result = new InputValidationResult();

        if (machine is null)
        {
            result.Add("MachineId", "The selected machine does not exist.");
        }
        else if (!machine.IsActive)
        {
            result.Add("MachineId", "The selected machine is inactive and cannot receive new production records.");
        }

        if (shift is null)
        {
            result.Add("ShiftId", "The selected shift does not exist.");
        }
        else if (!shift.IsActive)
        {
            result.Add("ShiftId", "The selected shift is inactive.");
        }

        if (productionDate == default)
        {
            result.Add("ProductionDate", "A production date is required.");
        }
        else if (productionDate > today)
        {
            result.Add("ProductionDate", "Production date cannot be in the future.");
        }

        if (plannedProductionMinutes is <= 0 or > 1440)
        {
            result.Add("PlannedProductionTimeMinutes", "Planned production time must be between 1 and 1,440 minutes.");
        }

        if (operatingTimeMinutes < 0)
        {
            result.Add("OperatingTimeMinutes", "Operating time cannot be negative.");
        }
        else if (plannedProductionMinutes > 0 && operatingTimeMinutes > plannedProductionMinutes)
        {
            result.Add("OperatingTimeMinutes", "Operating time cannot exceed planned production time.");
        }

        if (idealCycleTimeSeconds <= 0)
        {
            result.Add("IdealCycleTimeSeconds", "Ideal cycle time must be greater than zero.");
        }

        if (totalProductionCount < 0)
        {
            result.Add("TotalProductionCount", "Total production count cannot be negative.");
        }

        if (goodProductionCount < 0)
        {
            result.Add("GoodProductionCount", "Good production count cannot be negative.");
        }

        if (rejectedProductionCount < 0)
        {
            result.Add("RejectedProductionCount", "Rejected production count cannot be negative.");
        }

        if (goodProductionCount > totalProductionCount)
        {
            result.Add("GoodProductionCount", "Good production count cannot exceed total production count.");
        }

        if (rejectedProductionCount > totalProductionCount)
        {
            result.Add("RejectedProductionCount", "Rejected production count cannot exceed total production count.");
        }

        if (totalProductionCount >= 0 &&
            goodProductionCount >= 0 &&
            rejectedProductionCount >= 0 &&
            goodProductionCount + rejectedProductionCount != totalProductionCount)
        {
            result.Add("RejectedProductionCount", "Good production plus rejected production must equal total production.");
        }

        return result;
    }

    public static InputValidationResult ValidateDowntimeRecord(
        Machine? machine,
        Shift? shift,
        DateOnly productionDate,
        TimeOnly startTime,
        TimeOnly endTime,
        DateOnly today,
        out int durationMinutes)
    {
        var result = new InputValidationResult();
        durationMinutes = 0;

        if (machine is null)
        {
            result.Add("MachineId", "The selected machine does not exist.");
        }
        else if (!machine.IsActive)
        {
            result.Add("MachineId", "The selected machine is inactive and cannot receive new downtime records.");
        }

        if (shift is null)
        {
            result.Add("ShiftId", "The selected shift does not exist.");
        }
        else if (!shift.IsActive)
        {
            result.Add("ShiftId", "The selected shift is inactive.");
        }

        if (productionDate == default)
        {
            result.Add("ProductionDate", "A production date is required.");
        }
        else if (productionDate > today)
        {
            result.Add("ProductionDate", "Production date cannot be in the future.");
        }

        durationMinutes = CalculateDurationMinutes(startTime, endTime);
        if (durationMinutes <= 0)
        {
            result.Add("EndTime", "End time must be later than start time. An overnight event may end on the following day.");
        }

        if (shift is not null && durationMinutes > 0)
        {
            var shiftStart = ToMinuteOfDay(shift.StartTime);
            var shiftEnd = ToMinuteOfDay(shift.EndTime);
            if (shift.IsOvernight)
            {
                shiftEnd += 24 * 60;
            }

            var startMinute = ToMinuteOfDay(startTime);
            var endMinute = ToMinuteOfDay(endTime);

            if (shift.IsOvernight && startMinute < shiftStart)
            {
                startMinute += 24 * 60;
                endMinute += 24 * 60;
            }

            if (endMinute <= startMinute)
            {
                endMinute += 24 * 60;
            }

            if (startMinute < shiftStart || endMinute > shiftEnd)
            {
                result.Add("StartTime", $"Downtime must fall within {shift.ShiftName} ({shift.Window}).");
            }
        }

        return result;
    }

    public static InputValidationResult ValidateMachine(
        string machineCode,
        string machineName,
        string department,
        string productionLine,
        string machineType,
        int plannedProductionMinutes,
        double idealCycleTimeSeconds)
    {
        var result = new InputValidationResult();

        if (string.IsNullOrWhiteSpace(machineCode))
        {
            result.Add("MachineCode", "Machine code is required.");
        }
        else if (machineCode.Trim().Length is < 2 or > 20)
        {
            result.Add("MachineCode", "Machine code must be between 2 and 20 characters.");
        }

        if (string.IsNullOrWhiteSpace(machineName))
        {
            result.Add("MachineName", "Machine name is required.");
        }

        if (string.IsNullOrWhiteSpace(department))
        {
            result.Add("Department", "Department is required.");
        }

        if (string.IsNullOrWhiteSpace(productionLine))
        {
            result.Add("ProductionLine", "Production line is required.");
        }

        if (string.IsNullOrWhiteSpace(machineType))
        {
            result.Add("MachineType", "Machine type is required.");
        }

        if (plannedProductionMinutes is <= 0 or > 1440)
        {
            result.Add("PlannedProductionMinutes", "Planned production time must be between 1 and 1,440 minutes.");
        }

        if (idealCycleTimeSeconds <= 0)
        {
            result.Add("IdealCycleTimeSeconds", "Ideal cycle time must be greater than zero.");
        }

        return result;
    }

    /// <summary>
    /// Calculates a positive duration between two local times. If the end time is
    /// earlier than the start time the event is treated as crossing midnight.
    /// Equal start and end times are invalid and return zero.
    /// </summary>
    public static int CalculateDurationMinutes(TimeOnly startTime, TimeOnly endTime)
    {
        if (startTime == endTime)
        {
            return 0;
        }

        var start = startTime.ToTimeSpan();
        var end = endTime.ToTimeSpan();
        if (end < start)
        {
            end = end.Add(TimeSpan.FromDays(1));
        }

        return (int)(end - start).TotalMinutes;
    }

    private static int ToMinuteOfDay(TimeOnly value) => value.Hour * 60 + value.Minute;
}
