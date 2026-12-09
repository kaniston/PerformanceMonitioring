namespace PerformanceMonitoring.Models;

/// <summary>Configurable alert conditions. No external notification is sent.</summary>
public enum AlertType
{
    OeeBelowTarget,
    AvailabilityBelowTarget,
    PerformanceBelowTarget,
    QualityBelowTarget,
    DowntimeExceeded,
    RejectionRateExceeded
}

public enum AlertSeverity
{
    Critical,
    Warning,
    Information
}

public static class AlertTypeExtensions
{
    public static string ToDisplayName(this AlertType type) => type switch
    {
        AlertType.OeeBelowTarget => "OEE below target",
        AlertType.AvailabilityBelowTarget => "Availability below target",
        AlertType.PerformanceBelowTarget => "Performance below target",
        AlertType.QualityBelowTarget => "Quality below target",
        AlertType.DowntimeExceeded => "Downtime above limit",
        AlertType.RejectionRateExceeded => "Rejection rate above limit",
        _ => type.ToString()
    };

    public static string ToMetricLabel(this AlertType type) => type switch
    {
        AlertType.DowntimeExceeded => "minutes",
        AlertType.RejectionRateExceeded => "%",
        _ => "%"
    };
}

public static class AlertSeverityExtensions
{
    public static string ToDisplayName(this AlertSeverity severity) => severity switch
    {
        AlertSeverity.Critical => "Critical",
        AlertSeverity.Warning => "Warning",
        AlertSeverity.Information => "Information",
        _ => severity.ToString()
    };

    public static string ToCssModifier(this AlertSeverity severity) => severity switch
    {
        AlertSeverity.Critical => "critical",
        AlertSeverity.Warning => "warning",
        _ => "info"
    };
}

/// <summary>
/// A demonstration alert generated from evaluated production data. Alerts are
/// held in memory only and are not delivered by email, SMS or any external service.
/// </summary>
public sealed class ProductionAlert
{
    public required string Id { get; init; }
    public required string DuplicateKey { get; init; }
    public required string MachineId { get; init; }
    public required string MachineCode { get; init; }
    public required string MachineName { get; init; }
    public required AlertType Type { get; init; }
    public required AlertSeverity Severity { get; init; }
    public required string Message { get; init; }
    public required DateTimeOffset TriggeredAt { get; init; }
    public required DateOnly ProductionDate { get; init; }
    public required string ShiftId { get; init; }
    public required string ShiftName { get; init; }
    public bool UsesEnteredRecords { get; init; }
    public double ActualValue { get; init; }
    public double ThresholdValue { get; init; }
    public required string MetricUnit { get; init; }
    public DateTimeOffset? AcknowledgedAt { get; init; }

    public bool IsAcknowledged => AcknowledgedAt.HasValue;

    public string StatusLabel => IsAcknowledged ? "Acknowledged" : "Open";

    public string DataSourceLabel =>
        UsesEnteredRecords ? "Entered records" : "Sample data";

    public ProductionAlert Acknowledge(DateTimeOffset acknowledgedAt) => new()
    {
        Id = Id,
        DuplicateKey = DuplicateKey,
        MachineId = MachineId,
        MachineCode = MachineCode,
        MachineName = MachineName,
        Type = Type,
        Severity = Severity,
        Message = Message,
        TriggeredAt = TriggeredAt,
        ProductionDate = ProductionDate,
        ShiftId = ShiftId,
        ShiftName = ShiftName,
        UsesEnteredRecords = UsesEnteredRecords,
        ActualValue = ActualValue,
        ThresholdValue = ThresholdValue,
        MetricUnit = MetricUnit,
        AcknowledgedAt = acknowledgedAt
    };
}

/// <summary>
/// Mutable process-local alert thresholds. In a database-backed release this
/// would be a persisted configuration table with an audit trail.
/// </summary>
public sealed class AlertRuleSet
{
    public bool AlertsEnabled { get; set; } = true;

    public double OeeWarningPercent { get; set; } = 70d;
    public double OeeCriticalPercent { get; set; } = 60d;

    public double AvailabilityWarningPercent { get; set; } = 85d;
    public double AvailabilityCriticalPercent { get; set; } = 75d;

    public double PerformanceWarningPercent { get; set; } = 90d;
    public double PerformanceCriticalPercent { get; set; } = 80d;

    public double QualityWarningPercent { get; set; } = 97d;
    public double QualityCriticalPercent { get; set; } = 95d;

    public int DowntimeWarningMinutes { get; set; } = 60;
    public int DowntimeCriticalMinutes { get; set; } = 120;

    public double RejectionWarningPercent { get; set; } = 3d;
    public double RejectionCriticalPercent { get; set; } = 5d;

    public string ThresholdBasis { get; set; } = "Demonstration thresholds";

    public AlertRuleSet Clone() => new()
    {
        AlertsEnabled = AlertsEnabled,
        OeeWarningPercent = OeeWarningPercent,
        OeeCriticalPercent = OeeCriticalPercent,
        AvailabilityWarningPercent = AvailabilityWarningPercent,
        AvailabilityCriticalPercent = AvailabilityCriticalPercent,
        PerformanceWarningPercent = PerformanceWarningPercent,
        PerformanceCriticalPercent = PerformanceCriticalPercent,
        QualityWarningPercent = QualityWarningPercent,
        QualityCriticalPercent = QualityCriticalPercent,
        DowntimeWarningMinutes = DowntimeWarningMinutes,
        DowntimeCriticalMinutes = DowntimeCriticalMinutes,
        RejectionWarningPercent = RejectionWarningPercent,
        RejectionCriticalPercent = RejectionCriticalPercent,
        ThresholdBasis = ThresholdBasis
    };
}

public sealed class AlertEvaluationResult
{
    public bool Succeeded { get; init; }
    public string Message { get; init; } = "";
    public int EvaluatedMachineShifts { get; init; }
    public int CreatedCount { get; init; }
    public int SkippedDuplicateCount { get; init; }
}

public sealed class AlertListViewModel
{
    public IReadOnlyList<ProductionAlert> Alerts { get; init; } = [];
    public required IReadOnlyList<Machine> MachineOptions { get; init; }
    public required IReadOnlyList<Shift> ShiftOptions { get; init; }
    public required AlertRuleSet Rules { get; init; }

    public string MachineId { get; init; } = "";
    public AlertSeverity? Severity { get; init; }
    public DateOnly? FromDate { get; init; }
    public DateOnly? ToDate { get; init; }
    public string Acknowledged { get; init; } = "all";
    public string ShiftId { get; init; } = "";

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 15;
    public int TotalCount { get; init; }
    public int TotalPages => PageSize > 0 ? Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize)) : 1;

    public int OpenCount { get; init; }
    public int CriticalCount { get; init; }
    public int WarningCount { get; init; }
    public int InformationCount { get; init; }

    public DateOnly EvaluationDate { get; init; } = DateOnly.FromDateTime(DateTime.Today);
    public string EvaluationShiftId { get; init; } = "";

    public bool HasFilters =>
        !string.IsNullOrWhiteSpace(MachineId) ||
        Severity.HasValue ||
        FromDate.HasValue ||
        ToDate.HasValue ||
        !string.IsNullOrWhiteSpace(ShiftId) ||
        !string.Equals(Acknowledged, "all", StringComparison.OrdinalIgnoreCase);
}

public sealed class AlertDetailsViewModel
{
    public required ProductionAlert Alert { get; init; }
}
