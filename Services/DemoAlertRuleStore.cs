using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Process-local alert-rule thresholds. Configuration supplies the starting
/// values; edits made on the Alerts page last only for this application session.
/// </summary>
public sealed class DemoAlertRuleStore
{
    private readonly object _sync = new();
    private readonly ILogger<DemoAlertRuleStore> _logger;
    private AlertRuleSet _rules;

    public DemoAlertRuleStore(IOptions<AlertSettings> settings, ILogger<DemoAlertRuleStore> logger)
    {
        _logger = logger;
        var value = settings.Value;
        _rules = new AlertRuleSet
        {
            AlertsEnabled = value.AlertsEnabled,
            OeeWarningPercent = value.OeeWarningPercent,
            OeeCriticalPercent = value.OeeCriticalPercent,
            AvailabilityWarningPercent = value.AvailabilityWarningPercent,
            AvailabilityCriticalPercent = value.AvailabilityCriticalPercent,
            PerformanceWarningPercent = value.PerformanceWarningPercent,
            PerformanceCriticalPercent = value.PerformanceCriticalPercent,
            QualityWarningPercent = value.QualityWarningPercent,
            QualityCriticalPercent = value.QualityCriticalPercent,
            DowntimeWarningMinutes = value.DowntimeWarningMinutes,
            DowntimeCriticalMinutes = value.DowntimeCriticalMinutes,
            RejectionWarningPercent = value.RejectionWarningPercent,
            RejectionCriticalPercent = value.RejectionCriticalPercent
        };
    }

    public AlertRuleSet GetRules()
    {
        lock (_sync)
        {
            return _rules.Clone();
        }
    }

    public ServiceResult UpdateRules(AlertRuleSet rules)
    {
        var errors = Validate(rules);
        if (errors.Count > 0)
        {
            return ServiceResult.Failure("Please correct the alert rule thresholds.", errors);
        }

        lock (_sync)
        {
            _rules = rules.Clone();
            _rules.ThresholdBasis = "Session demonstration thresholds";
        }

        _logger.LogInformation("Updated session-only demonstration alert rule thresholds.");

        return ServiceResult.Success(
            "Alert thresholds updated for this session. No external notifications are sent.");
    }

    private static Dictionary<string, string[]> Validate(AlertRuleSet rules)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        ValidateHigherIsBetter(
            rules.OeeWarningPercent,
            rules.OeeCriticalPercent,
            nameof(rules.OeeWarningPercent),
            "OEE",
            errors);
        ValidateHigherIsBetter(
            rules.AvailabilityWarningPercent,
            rules.AvailabilityCriticalPercent,
            nameof(rules.AvailabilityWarningPercent),
            "Availability",
            errors);
        ValidateHigherIsBetter(
            rules.PerformanceWarningPercent,
            rules.PerformanceCriticalPercent,
            nameof(rules.PerformanceWarningPercent),
            "Performance",
            errors);
        ValidateHigherIsBetter(
            rules.QualityWarningPercent,
            rules.QualityCriticalPercent,
            nameof(rules.QualityWarningPercent),
            "Quality",
            errors);

        if (rules.DowntimeWarningMinutes <= 0)
        {
            errors[nameof(rules.DowntimeWarningMinutes)] =
                ["Downtime warning limit must be greater than zero."];
        }
        else if (rules.DowntimeCriticalMinutes <= rules.DowntimeWarningMinutes)
        {
            errors[nameof(rules.DowntimeCriticalMinutes)] =
                ["Downtime critical limit must be higher than the warning limit."];
        }

        if (rules.RejectionWarningPercent < 0 || rules.RejectionWarningPercent > 100)
        {
            errors[nameof(rules.RejectionWarningPercent)] =
                ["Rejection warning rate must be between 0 and 100%."];
        }
        else if (rules.RejectionCriticalPercent <= rules.RejectionWarningPercent ||
                 rules.RejectionCriticalPercent > 100)
        {
            errors[nameof(rules.RejectionCriticalPercent)] =
                ["Rejection critical rate must be above the warning rate and at most 100%."];
        }

        return errors;
    }

    private static void ValidateHigherIsBetter(
        double warning,
        double critical,
        string field,
        string label,
        IDictionary<string, string[]> errors)
    {
        if (warning < 0 || warning > 100)
        {
            errors[field] = [$"{label} warning threshold must be between 0 and 100%."];
        }
        else if (critical < 0 || critical >= warning)
        {
            errors[field] =
                [$"{label} critical threshold must be below the warning threshold and at least 0%."];
        }
    }
}
