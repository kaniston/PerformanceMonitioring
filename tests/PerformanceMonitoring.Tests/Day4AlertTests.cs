using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services;

namespace PerformanceMonitoring.Tests;

public sealed class Day4AlertTests
{
    private static readonly DateOnly FirstDate = new(2026, 12, 1);

    [Fact]
    public async Task Evaluate_CreatesAlertsForSelectedShiftAndSuppressesOpenDuplicates()
    {
        var context = Day4TestFactory.Create();

        var first = await context.AlertService.EvaluateAsync(FirstDate, "A");
        Assert.True(first.Succeeded);
        Assert.Equal(5, first.EvaluatedMachineShifts);
        Assert.True(first.CreatedCount > 0);
        Assert.Equal(0, first.SkippedDuplicateCount);

        var alerts = context.AlertStore.GetAll();
        Assert.Equal(first.CreatedCount, alerts.Count);
        Assert.All(alerts, alert => Assert.Equal(FirstDate, alert.ProductionDate));
        Assert.All(alerts, alert => Assert.Equal("A", alert.ShiftId));
        Assert.All(alerts, alert => Assert.False(alert.IsAcknowledged));
        Assert.Contains(alerts, alert => alert.Type == AlertType.OeeBelowTarget);
        Assert.Contains(alerts, alert => alert.Type == AlertType.QualityBelowTarget);
        Assert.Contains(alerts, alert => alert.Type == AlertType.DowntimeExceeded);
        Assert.Contains(
            alerts,
            alert => alert.Type == AlertType.DowntimeExceeded &&
                     alert.Severity == AlertSeverity.Critical);

        var second = await context.AlertService.EvaluateAsync(FirstDate, "A");
        Assert.True(second.Succeeded);
        Assert.Equal(0, second.CreatedCount);
        Assert.Equal(first.CreatedCount, second.SkippedDuplicateCount);
        Assert.Equal(first.CreatedCount, context.AlertStore.GetAll().Count);
        Assert.Contains("already had an alert", second.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Acknowledgement_BlocksOnlyTheOpenDuplicateAndCanBeRecreated()
    {
        var context = Day4TestFactory.Create();
        await context.AlertService.EvaluateAsync(FirstDate, "A");
        var original = context.AlertStore.GetAll().First();

        var acknowledged = await context.AlertService.AcknowledgeAsync(original.Id);
        Assert.True(acknowledged.Succeeded);
        Assert.Contains("session-only", acknowledged.Message, StringComparison.OrdinalIgnoreCase);

        var stored = context.AlertStore.GetById(original.Id);
        Assert.NotNull(stored);
        Assert.True(stored!.IsAcknowledged);
        Assert.Equal("Acknowledged", stored.StatusLabel);

        var duplicateAcknowledgement = await context.AlertService.AcknowledgeAsync(original.Id);
        Assert.False(duplicateAcknowledgement.Succeeded);

        var missing = await context.AlertService.AcknowledgeAsync("does-not-exist");
        Assert.False(missing.Succeeded);

        var reEvaluation = await context.AlertService.EvaluateAsync(FirstDate, "A");
        Assert.True(reEvaluation.Succeeded);
        Assert.True(reEvaluation.CreatedCount > 0);

        var matchingKey = context.AlertStore.GetAll()
            .Where(alert => string.Equals(alert.DuplicateKey, original.DuplicateKey, StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Equal(2, matchingKey.Count);
        Assert.Single(matchingKey, alert => !alert.IsAcknowledged);
        Assert.Single(matchingKey, alert => alert.IsAcknowledged);
    }

    [Fact]
    public async Task GetList_FiltersByMachineSeverityShiftDateAndAcknowledgement()
    {
        var context = Day4TestFactory.Create();
        await context.AlertService.EvaluateAsync(FirstDate, shiftId: null);

        var all = await context.AlertService.GetListAsync(
            machineId: null,
            severity: null,
            fromDate: FirstDate,
            toDate: FirstDate,
            acknowledged: "all",
            shiftId: null,
            page: 1,
            pageSize: 100);
        Assert.Equal(context.AlertStore.GetAll().Count, all.TotalCount);
        Assert.Equal(all.TotalCount, all.Alerts.Count);
        Assert.All(all.Alerts, alert => Assert.Equal(FirstDate, alert.ProductionDate));
        Assert.Equal(3, all.ShiftOptions.Count);
        Assert.Equal(5, all.MachineOptions.Count);

        var filtered = await context.AlertService.GetListAsync(
            machineId: "pnt-01",
            severity: AlertSeverity.Critical,
            fromDate: FirstDate,
            toDate: FirstDate,
            acknowledged: "open",
            shiftId: "A",
            page: 1,
            pageSize: 50);

        Assert.NotEmpty(filtered.Alerts);
        Assert.All(filtered.Alerts, alert =>
        {
            Assert.Equal("pnt-01", alert.MachineId);
            Assert.Equal(AlertSeverity.Critical, alert.Severity);
            Assert.Equal("A", alert.ShiftId);
            Assert.Equal(FirstDate, alert.ProductionDate);
            Assert.False(alert.IsAcknowledged);
        });
        Assert.Contains(filtered.Alerts, alert => alert.Type == AlertType.AvailabilityBelowTarget);
        Assert.Contains(filtered.Alerts, alert => alert.Type == AlertType.DowntimeExceeded);

        var target = filtered.Alerts[0];
        Assert.True((await context.AlertService.AcknowledgeAsync(target.Id)).Succeeded);

        var acknowledgedOnly = await context.AlertService.GetListAsync(
            machineId: "pnt-01",
            severity: AlertSeverity.Critical,
            fromDate: FirstDate,
            toDate: FirstDate,
            acknowledged: "acknowledged",
            shiftId: "A",
            page: 1,
            pageSize: 50);
        Assert.Single(acknowledgedOnly.Alerts);
        Assert.Equal(target.Id, acknowledgedOnly.Alerts[0].Id);

        var openOnly = await context.AlertService.GetListAsync(
            machineId: "pnt-01",
            severity: AlertSeverity.Critical,
            fromDate: FirstDate,
            toDate: FirstDate,
            acknowledged: "open",
            shiftId: "A",
            page: 1,
            pageSize: 50);
        Assert.DoesNotContain(openOnly.Alerts, alert => alert.Id == target.Id);

        var outsideDate = await context.AlertService.GetListAsync(
            machineId: null,
            severity: null,
            fromDate: FirstDate.AddDays(1),
            toDate: FirstDate.AddDays(2),
            acknowledged: "all",
            shiftId: null,
            page: 1,
            pageSize: 50);
        Assert.Empty(outsideDate.Alerts);
        Assert.Equal(0, outsideDate.TotalCount);
    }

    [Fact]
    public async Task Evaluate_UsesConfiguredCriticalThresholdsForSeverity()
    {
        var context = Day4TestFactory.Create();
        var rules = context.RuleStore.GetRules();
        rules.AvailabilityWarningPercent = 95;
        rules.AvailabilityCriticalPercent = 90;
        Assert.True(context.RuleStore.UpdateRules(rules).Succeeded);

        var result = await context.AlertService.EvaluateAsync(FirstDate, "A");
        Assert.True(result.Succeeded);

        var availabilityAlerts = context.AlertStore.GetAll()
            .Where(alert => alert.Type == AlertType.AvailabilityBelowTarget)
            .ToList();
        Assert.NotEmpty(availabilityAlerts);
        Assert.All(availabilityAlerts, alert => Assert.Equal(AlertSeverity.Critical, alert.Severity));
        Assert.All(availabilityAlerts, alert => Assert.Contains("critical threshold", alert.Message));
        Assert.All(availabilityAlerts, alert => Assert.True(alert.ThresholdValue >= 0));
    }

    [Fact]
    public async Task Evaluate_WhenDisabledCreatesNoAlerts()
    {
        var context = Day4TestFactory.Create();
        var rules = context.RuleStore.GetRules();
        rules.AlertsEnabled = false;
        Assert.True(context.RuleStore.UpdateRules(rules).Succeeded);

        var result = await context.AlertService.EvaluateAsync(FirstDate, "A");

        Assert.True(result.Succeeded);
        Assert.Equal(0, result.CreatedCount);
        Assert.Equal(0, result.EvaluatedMachineShifts);
        Assert.Contains("disabled", result.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(context.AlertStore.GetAll());
    }

    [Fact]
    public void RuleStore_ValidatesThresholdOrderingAndPersistsValidValues()
    {
        var context = Day4TestFactory.Create();
        var invalid = context.RuleStore.GetRules();
        invalid.OeeWarningPercent = 60;
        invalid.OeeCriticalPercent = 70;
        invalid.DowntimeWarningMinutes = 120;
        invalid.DowntimeCriticalMinutes = 60;
        invalid.RejectionWarningPercent = 5;
        invalid.RejectionCriticalPercent = 3;

        var rejected = context.RuleStore.UpdateRules(invalid);
        Assert.False(rejected.Succeeded);
        Assert.Contains(nameof(AlertRuleSet.OeeWarningPercent), rejected.Errors.Keys);
        Assert.Contains(nameof(AlertRuleSet.DowntimeCriticalMinutes), rejected.Errors.Keys);
        Assert.Contains(nameof(AlertRuleSet.RejectionCriticalPercent), rejected.Errors.Keys);

        var valid = context.RuleStore.GetRules();
        valid.OeeWarningPercent = 82;
        valid.OeeCriticalPercent = 75;
        valid.DowntimeWarningMinutes = 45;
        valid.DowntimeCriticalMinutes = 100;

        var accepted = context.RuleStore.UpdateRules(valid);
        Assert.True(accepted.Succeeded);
        Assert.Equal("Session demonstration thresholds", context.RuleStore.GetRules().ThresholdBasis);
        Assert.Equal(82, context.RuleStore.GetRules().OeeWarningPercent);
        Assert.Equal(100, context.RuleStore.GetRules().DowntimeCriticalMinutes);
    }
}
