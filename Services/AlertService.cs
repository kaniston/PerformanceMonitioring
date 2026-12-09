using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Services;

public interface IAlertService
{
    Task<AlertListViewModel> GetListAsync(
        string? machineId,
        AlertSeverity? severity,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? acknowledged,
        string? shiftId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default);

    Task<AlertDetailsViewModel?> GetDetailsAsync(
        string alertId,
        CancellationToken cancellationToken = default);

    Task<AlertEvaluationResult> EvaluateAsync(
        DateOnly productionDate,
        string? shiftId,
        CancellationToken cancellationToken = default);

    Task<ServiceResult> AcknowledgeAsync(
        string alertId,
        CancellationToken cancellationToken = default);

    IReadOnlyList<ProductionAlert> GetRecent(int count);

    int CountUnacknowledged();

    AlertRuleSet GetRules();

    ServiceResult UpdateRules(AlertRuleSet rules);
}

/// <summary>
/// Evaluates configurable demonstration alert rules against server-calculated
/// date/shift metrics. Alerts are generated on demand, not by a live monitor, and
/// duplicate open conditions are suppressed.
/// </summary>
public sealed class AlertService : IAlertService
{
    private readonly IOeeRangeService _rangeService;
    private readonly IDemoTargetService _targetService;
    private readonly DemoAlertRuleStore _ruleStore;
    private readonly InMemoryAlertStore _alertStore;
    private readonly IMachineRepository _machineRepository;
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<AlertService> _logger;

    public AlertService(
        IOeeRangeService rangeService,
        IDemoTargetService targetService,
        DemoAlertRuleStore ruleStore,
        InMemoryAlertStore alertStore,
        IMachineRepository machineRepository,
        IShiftRepository shiftRepository,
        ILogger<AlertService> logger)
    {
        _rangeService = rangeService;
        _targetService = targetService;
        _ruleStore = ruleStore;
        _alertStore = alertStore;
        _machineRepository = machineRepository;
        _shiftRepository = shiftRepository;
        _logger = logger;
    }

    public async Task<AlertListViewModel> GetListAsync(
        string? machineId,
        AlertSeverity? severity,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? acknowledged,
        string? shiftId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var machines = (await _machineRepository.GetAllAsync(cancellationToken))
            .OrderBy(machine => machine.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var shifts = (await _shiftRepository.GetAllAsync(cancellationToken))
            .Where(shift => shift.IsActive)
            .OrderBy(shift => shift.Id, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var normalizedMachineId = machines.FirstOrDefault(machine =>
            string.Equals(machine.Id, machineId, StringComparison.OrdinalIgnoreCase))?.Id ?? "";
        var normalizedShiftId = shifts.FirstOrDefault(shift =>
            string.Equals(shift.Id, shiftId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(shift.ShiftName, shiftId, StringComparison.OrdinalIgnoreCase))?.Id ?? "";
        var acknowledgedFilter = NormalizeAcknowledged(acknowledged);

        IEnumerable<ProductionAlert> query = _alertStore.GetAll();

        if (!string.IsNullOrWhiteSpace(normalizedMachineId))
        {
            query = query.Where(alert =>
                string.Equals(alert.MachineId, normalizedMachineId, StringComparison.OrdinalIgnoreCase));
        }

        if (severity.HasValue)
        {
            query = query.Where(alert => alert.Severity == severity.Value);
        }

        if (!string.IsNullOrWhiteSpace(normalizedShiftId))
        {
            query = query.Where(alert =>
                string.Equals(alert.ShiftId, normalizedShiftId, StringComparison.OrdinalIgnoreCase));
        }

        if (fromDate.HasValue)
        {
            query = query.Where(alert => alert.ProductionDate >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(alert => alert.ProductionDate <= toDate.Value);
        }

        query = acknowledgedFilter switch
        {
            "open" => query.Where(alert => !alert.IsAcknowledged),
            "acknowledged" => query.Where(alert => alert.IsAcknowledged),
            _ => query
        };

        var filtered = query
            .OrderByDescending(alert => alert.TriggeredAt)
            .ThenBy(alert => alert.MachineCode, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var pageSizeValue = Math.Clamp(pageSize, 5, 100);
        var totalPages = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSizeValue));
        var pageValue = Math.Clamp(page, 1, totalPages);
        var alerts = filtered
            .Skip((pageValue - 1) * pageSizeValue)
            .Take(pageSizeValue)
            .ToList();

        return new AlertListViewModel
        {
            Alerts = alerts,
            MachineOptions = machines,
            ShiftOptions = shifts,
            Rules = _ruleStore.GetRules(),
            MachineId = normalizedMachineId,
            Severity = severity,
            FromDate = fromDate,
            ToDate = toDate,
            Acknowledged = acknowledgedFilter,
            ShiftId = normalizedShiftId,
            Page = pageValue,
            PageSize = pageSizeValue,
            TotalCount = filtered.Count,
            OpenCount = filtered.Count(alert => !alert.IsAcknowledged),
            CriticalCount = filtered.Count(alert => alert.Severity == AlertSeverity.Critical),
            WarningCount = filtered.Count(alert => alert.Severity == AlertSeverity.Warning),
            InformationCount = filtered.Count(alert => alert.Severity == AlertSeverity.Information),
            EvaluationDate = DateOnly.FromDateTime(DateTime.Today),
            EvaluationShiftId = normalizedShiftId
        };
    }

    public Task<AlertDetailsViewModel?> GetDetailsAsync(
        string alertId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var alert = _alertStore.GetById(alertId);
        return Task.FromResult(alert is null ? null : new AlertDetailsViewModel { Alert = alert });
    }

    public async Task<AlertEvaluationResult> EvaluateAsync(
        DateOnly productionDate,
        string? shiftId,
        CancellationToken cancellationToken = default)
    {
        var rules = _ruleStore.GetRules();
        if (!rules.AlertsEnabled)
        {
            return new AlertEvaluationResult
            {
                Succeeded = true,
                Message = "Alert evaluation is disabled in the demonstration rules. No alerts were generated."
            };
        }

        var data = await _rangeService.GetRangeAsync(
            productionDate,
            productionDate,
            machineId: null,
            shiftId: shiftId,
            cancellationToken);
        var targets = _targetService.GetTargets();
        var now = DateTimeOffset.Now;
        var created = 0;
        var skipped = 0;
        var evaluated = 0;

        foreach (var period in data.Periods)
        {
            foreach (var (machineId, metrics) in period.MachineMetrics)
            {
                var machine = period.Machines.FirstOrDefault(candidate =>
                    string.Equals(candidate.Id, machineId, StringComparison.OrdinalIgnoreCase));
                if (machine is null)
                {
                    continue;
                }

                evaluated++;

                var candidates = new List<AlertCandidate>();

                AddHigherIsBetterCandidate(
                    candidates,
                    AlertType.OeeBelowTarget,
                    "OEE",
                    metrics.OeePercent,
                    targets.OeeTargetPercent,
                    rules.OeeWarningPercent,
                    rules.OeeCriticalPercent);
                AddHigherIsBetterCandidate(
                    candidates,
                    AlertType.AvailabilityBelowTarget,
                    "Availability",
                    metrics.AvailabilityPercent,
                    targets.AvailabilityTargetPercent,
                    rules.AvailabilityWarningPercent,
                    rules.AvailabilityCriticalPercent);
                AddHigherIsBetterCandidate(
                    candidates,
                    AlertType.PerformanceBelowTarget,
                    "Performance",
                    metrics.PerformancePercent,
                    targets.PerformanceTargetPercent,
                    rules.PerformanceWarningPercent,
                    rules.PerformanceCriticalPercent);
                AddHigherIsBetterCandidate(
                    candidates,
                    AlertType.QualityBelowTarget,
                    "Quality",
                    metrics.QualityPercent,
                    targets.QualityTargetPercent,
                    rules.QualityWarningPercent,
                    rules.QualityCriticalPercent);

                AddDowntimeCandidate(
                    candidates,
                    metrics.DowntimeMinutes,
                    rules.DowntimeWarningMinutes,
                    rules.DowntimeCriticalMinutes);
                AddRejectionCandidate(
                    candidates,
                    metrics.ScrapRatePercent,
                    rules.RejectionWarningPercent,
                    rules.RejectionCriticalPercent);

                foreach (var candidate in candidates)
                {
                    var alert = new ProductionAlert
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        DuplicateKey =
                            $"{productionDate:yyyyMMdd}|{period.Shift.Id}|{machine.Id}|{candidate.Type}",
                        MachineId = machine.Id,
                        MachineCode = machine.MachineCode,
                        MachineName = machine.MachineName,
                        Type = candidate.Type,
                        Severity = candidate.Severity,
                        Message = candidate.Message,
                        TriggeredAt = now,
                        ProductionDate = productionDate,
                        ShiftId = period.Shift.Id,
                        ShiftName = period.Shift.ShiftName,
                        UsesEnteredRecords = period.UsesEnteredRecords,
                        ActualValue = candidate.ActualValue,
                        ThresholdValue = candidate.ThresholdValue,
                        MetricUnit = candidate.Type.ToMetricLabel()
                    };

                    if (_alertStore.AddIfNotDuplicate(alert))
                    {
                        created++;
                    }
                    else
                    {
                        skipped++;
                    }
                }
            }
        }

        _logger.LogInformation(
            "Evaluated demonstration alerts for {ProductionDate}, shift {ShiftId}: {Created} created, {Skipped} duplicate open condition(s) skipped.",
            productionDate,
            string.IsNullOrWhiteSpace(shiftId) ? "All shifts" : shiftId,
            created,
            skipped);

        return new AlertEvaluationResult
        {
            Succeeded = true,
            Message = created == 0 && skipped > 0
                ? $"Evaluation completed for {evaluated:N0} machine-shift row(s). No new alerts: {skipped:N0} open condition(s) already had an alert."
                : $"Evaluation completed for {evaluated:N0} machine-shift row(s). Created {created:N0} alert(s); skipped {skipped:N0} duplicate open condition(s).",
            EvaluatedMachineShifts = evaluated,
            CreatedCount = created,
            SkippedDuplicateCount = skipped
        };
    }

    public Task<ServiceResult> AcknowledgeAsync(
        string alertId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var updated = _alertStore.Acknowledge(alertId, DateTimeOffset.Now);
        if (updated is null)
        {
            return Task.FromResult(ServiceResult.Failure(
                "The alert was not found or had already been acknowledged."));
        }

        _logger.LogInformation(
            "Acknowledged demonstration alert {AlertId} for {MachineCode}, {ProductionDate}, shift {ShiftId}. This log is not a persistent audit trail.",
            updated.Id,
            updated.MachineCode,
            updated.ProductionDate,
            updated.ShiftId);

        return Task.FromResult(ServiceResult.Success(
            $"Alert acknowledged at {updated.AcknowledgedAt:HH:mm} on {updated.AcknowledgedAt:dd MMM yyyy}. Acknowledgement is session-only."));
    }

    public IReadOnlyList<ProductionAlert> GetRecent(int count) => _alertStore.GetRecent(count);

    public int CountUnacknowledged() => _alertStore.CountUnacknowledged();

    public AlertRuleSet GetRules() => _ruleStore.GetRules();

    public ServiceResult UpdateRules(AlertRuleSet rules) => _ruleStore.UpdateRules(rules);

    private static void AddHigherIsBetterCandidate(
        ICollection<AlertCandidate> candidates,
        AlertType type,
        string label,
        double actual,
        double target,
        double warning,
        double critical)
    {
        if (actual >= target)
        {
            return;
        }

        var severity = actual < critical
            ? AlertSeverity.Critical
            : actual < warning
                ? AlertSeverity.Warning
                : AlertSeverity.Information;

        var threshold = severity switch
        {
            AlertSeverity.Critical => critical,
            AlertSeverity.Warning => warning,
            _ => target
        };

        var thresholdLabel = severity switch
        {
            AlertSeverity.Critical => "critical threshold",
            AlertSeverity.Warning => "warning threshold",
            _ => "demonstration target"
        };

        candidates.Add(new AlertCandidate
        {
            Type = type,
            Severity = severity,
            ActualValue = actual,
            ThresholdValue = threshold,
            Message = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{label} is {actual:0.00}%, below the {threshold:0.0}% {thresholdLabel}. Target {target:0.0}%, warning {warning:0.0}%, critical {critical:0.0}%.")
        });
    }

    private static void AddDowntimeCandidate(
        ICollection<AlertCandidate> candidates,
        int actualMinutes,
        int warningMinutes,
        int criticalMinutes)
    {
        if (actualMinutes < warningMinutes)
        {
            return;
        }

        var severity = actualMinutes >= criticalMinutes
            ? AlertSeverity.Critical
            : AlertSeverity.Warning;
        var threshold = severity == AlertSeverity.Critical ? criticalMinutes : warningMinutes;

        candidates.Add(new AlertCandidate
        {
            Type = AlertType.DowntimeExceeded,
            Severity = severity,
            ActualValue = actualMinutes,
            ThresholdValue = threshold,
            Message = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"Downtime is {actualMinutes:N0} min, above the {threshold:N0} min {(severity == AlertSeverity.Critical ? "critical" : "warning")} threshold.")
        });
    }

    private static void AddRejectionCandidate(
        ICollection<AlertCandidate> candidates,
        double rejectionPercent,
        double warningPercent,
        double criticalPercent)
    {
        if (rejectionPercent < warningPercent)
        {
            return;
        }

        var severity = rejectionPercent >= criticalPercent
            ? AlertSeverity.Critical
            : AlertSeverity.Warning;
        var threshold = severity == AlertSeverity.Critical ? criticalPercent : warningPercent;

        candidates.Add(new AlertCandidate
        {
            Type = AlertType.RejectionRateExceeded,
            Severity = severity,
            ActualValue = rejectionPercent,
            ThresholdValue = threshold,
            Message = string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"Rejection rate is {rejectionPercent:0.00}%, above the {threshold:0.00}% {(severity == AlertSeverity.Critical ? "critical" : "warning")} threshold.")
        });
    }

    private static string NormalizeAcknowledged(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "open" => "open",
        "acknowledged" => "acknowledged",
        _ => "all"
    };

    private sealed class AlertCandidate
    {
        public required AlertType Type { get; init; }
        public required AlertSeverity Severity { get; init; }
        public required string Message { get; init; }
        public double ActualValue { get; init; }
        public double ThresholdValue { get; init; }
    }
}
