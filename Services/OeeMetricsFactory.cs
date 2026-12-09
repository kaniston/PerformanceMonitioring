using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Converts machine records into OEE metrics through the single calculator.
/// Sample records derive operating time from recorded downtime; entered records
/// carry their own planned and operating minutes. No formula is duplicated here.
/// </summary>
public sealed class OeeMetricsFactory
{
    private readonly OeeCalculator _calculator;

    public OeeMetricsFactory(OeeCalculator calculator)
    {
        _calculator = calculator;
    }

    public OeeMetrics Build(
        Machine machine,
        IReadOnlyList<ProductionRecord> production,
        IReadOnlyList<DowntimeRecord> downtime,
        bool usesEnteredRecords)
    {
        var totalCount = production.Sum(record => record.TotalProductionCount);
        var goodCount = production.Sum(record => record.GoodProductionCount);

        var plannedMinutes = usesEnteredRecords
            ? production.Sum(record => record.PlannedProductionTimeMinutes)
            : machine.PlannedProductionMinutes;

        if (plannedMinutes <= 0)
        {
            plannedMinutes = machine.PlannedProductionMinutes;
        }

        if (plannedMinutes <= 0)
        {
            throw new InvalidOperationException(
                $"Machine '{machine.MachineCode}' has no planned production time.");
        }

        var idealCycleTime = production
            .Select(record => record.IdealCycleTimeSeconds)
            .FirstOrDefault(seconds => seconds > 0);
        if (idealCycleTime <= 0)
        {
            idealCycleTime = machine.IdealCycleTimeSeconds;
        }

        if (usesEnteredRecords)
        {
            var recordedOperatingMinutes = production.Sum(record => record.OperatingTimeMinutes);
            return _calculator.CalculateMachineWithOperatingTime(
                plannedMinutes,
                recordedOperatingMinutes,
                idealCycleTime,
                totalCount,
                goodCount);
        }

        var downtimeMinutes = downtime.Sum(record => record.DurationMinutes);
        return _calculator.CalculateMachine(
            plannedMinutes,
            downtimeMinutes,
            idealCycleTime,
            totalCount,
            goodCount);
    }

    public OeeMetrics Build(SampleDataset dataset, Machine machine) =>
        Build(
            machine,
            dataset.ProductionRecords
                .Where(record => string.Equals(record.MachineId, machine.Id, StringComparison.OrdinalIgnoreCase))
                .ToList(),
            dataset.DowntimeRecords
                .Where(record => string.Equals(record.MachineId, machine.Id, StringComparison.OrdinalIgnoreCase))
                .ToList(),
            dataset.UsesEnteredRecords);
}
