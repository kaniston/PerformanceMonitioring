using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Data.InMemory;
using PerformanceMonitoring.Repositories.Implementations;
using PerformanceMonitoring.Services;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Tests;

/// <summary>
/// Builds isolated Day 4 services backed by a fresh process-local store. No
/// database or network dependency is involved.
/// </summary>
internal sealed class Day4TestContext
{
    public required DemoProductionDataStore Store { get; init; }
    public required InMemoryMachineRepository Machines { get; init; }
    public required InMemoryProductionRecordRepository Production { get; init; }
    public required InMemoryDowntimeRecordRepository Downtime { get; init; }
    public required InMemoryShiftRepository Shifts { get; init; }
    public required OeeCalculator Calculator { get; init; }
    public required OeeRangeService RangeService { get; init; }
    public required AnalyticsService AnalyticsService { get; init; }
    public required DemoTargetStore TargetStore { get; init; }
    public required DemoAlertRuleStore RuleStore { get; init; }
    public required InMemoryAlertStore AlertStore { get; init; }
    public required AlertService AlertService { get; init; }
    public required ReportService ReportService { get; init; }
    public required ReportCsvService CsvService { get; init; }
}

internal static class Day4TestFactory
{
    public static Day4TestContext Create()
    {
        var store = new DemoProductionDataStore();
        var machines = new InMemoryMachineRepository(store);
        var production = new InMemoryProductionRecordRepository(store);
        var downtime = new InMemoryDowntimeRecordRepository(store);
        var shifts = new InMemoryShiftRepository(store);
        var calculator = new OeeCalculator();
        var metricsFactory = new OeeMetricsFactory(calculator);

        var dashboardSettings = Options.Create(new DashboardSettings
        {
            PlantName = "Demo Plant 01",
            ShiftName = "Shift A",
            ShiftStartHour = 6,
            ShiftDurationHours = 8,
            IsSampleData = true
        });
        var sampleProvider = new SampleDataProvider(dashboardSettings);
        var rangeService = new OeeRangeService(
            machines,
            shifts,
            production,
            downtime,
            sampleProvider,
            metricsFactory,
            calculator,
            NullLogger<OeeRangeService>.Instance);

        var oeeSettings = Options.Create(new OeeSettings());
        var targetStore = new DemoTargetStore(oeeSettings, NullLogger<DemoTargetStore>.Instance);
        var lossService = new LossAnalysisService();
        var analyticsService = new AnalyticsService(
            rangeService,
            calculator,
            lossService,
            targetStore,
            oeeSettings,
            machines,
            shifts,
            NullLogger<AnalyticsService>.Instance);

        var alertSettings = Options.Create(new AlertSettings());
        var ruleStore = new DemoAlertRuleStore(alertSettings, NullLogger<DemoAlertRuleStore>.Instance);
        var alertStore = new InMemoryAlertStore();
        var alertService = new AlertService(
            rangeService,
            targetStore,
            ruleStore,
            alertStore,
            machines,
            shifts,
            NullLogger<AlertService>.Instance);

        var reportService = new ReportService(
            rangeService,
            calculator,
            lossService,
            targetStore,
            oeeSettings,
            machines,
            shifts,
            NullLogger<ReportService>.Instance);

        return new Day4TestContext
        {
            Store = store,
            Machines = machines,
            Production = production,
            Downtime = downtime,
            Shifts = shifts,
            Calculator = calculator,
            RangeService = rangeService,
            AnalyticsService = analyticsService,
            TargetStore = targetStore,
            RuleStore = ruleStore,
            AlertStore = alertStore,
            AlertService = alertService,
            ReportService = reportService,
            CsvService = new ReportCsvService()
        };
    }
}
