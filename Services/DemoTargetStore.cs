using Microsoft.Extensions.Options;
using PerformanceMonitoring.Configuration;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Services;

public interface IDemoTargetService
{
    DemoTargets GetTargets();

    ServiceResult UpdateTargets(DemoTargetUpdate update);
}

/// <summary>
/// Process-local demonstration targets. They start from configuration and can be
/// changed on the Analytics page for this session only. No official company target
/// is implied or stored permanently.
/// </summary>
public sealed class DemoTargetStore : IDemoTargetService
{
    private readonly object _sync = new();
    private readonly OeeSettings _settings;
    private readonly ILogger<DemoTargetStore> _logger;
    private DemoTargets _targets;

    public DemoTargetStore(IOptions<OeeSettings> settings, ILogger<DemoTargetStore> logger)
    {
        _settings = settings.Value;
        _logger = logger;
        _targets = DemoTargets.FromSettings(_settings);
    }

    public DemoTargets GetTargets()
    {
        lock (_sync)
        {
            return _targets;
        }
    }

    public ServiceResult UpdateTargets(DemoTargetUpdate update)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        if (update.OeeTargetPercent <= _settings.WarningOeePercent)
        {
            errors[nameof(update.OeeTargetPercent)] =
                [$"OEE target must be above the configured warning threshold ({_settings.WarningOeePercent:0.#}%)."];
        }

        if (update.AvailabilityTargetPercent <= _settings.AvailabilityWarningPercent)
        {
            errors[nameof(update.AvailabilityTargetPercent)] =
                [$"Availability target must be above the configured warning threshold ({_settings.AvailabilityWarningPercent:0.#}%)."];
        }

        if (update.PerformanceTargetPercent <= _settings.PerformanceWarningPercent)
        {
            errors[nameof(update.PerformanceTargetPercent)] =
                [$"Performance target must be above the configured warning threshold ({_settings.PerformanceWarningPercent:0.#}%)."];
        }

        if (update.QualityTargetPercent <= _settings.QualityWarningPercent)
        {
            errors[nameof(update.QualityTargetPercent)] =
                [$"Quality target must be above the configured warning threshold ({_settings.QualityWarningPercent:0.#}%)."];
        }

        if (update.ProductionTargetUnitsPerMachineShift <= 0)
        {
            errors[nameof(update.ProductionTargetUnitsPerMachineShift)] =
                ["Production target must be greater than zero."];
        }

        if (errors.Count > 0)
        {
            return ServiceResult.Failure(
                "Please correct the demonstration target values.",
                errors);
        }

        lock (_sync)
        {
            _targets = new DemoTargets
            {
                OeeTargetPercent = update.OeeTargetPercent,
                AvailabilityTargetPercent = update.AvailabilityTargetPercent,
                PerformanceTargetPercent = update.PerformanceTargetPercent,
                QualityTargetPercent = update.QualityTargetPercent,
                ProductionTargetUnitsPerMachineShift = update.ProductionTargetUnitsPerMachineShift,
                LastUpdatedAt = DateTimeOffset.Now
            };
        }

        _logger.LogInformation(
            "Updated session-only demonstration targets: OEE {Oee}%, A {Availability}%, P {Performance}%, Q {Quality}%, production {Production} units/machine-shift.",
            update.OeeTargetPercent,
            update.AvailabilityTargetPercent,
            update.PerformanceTargetPercent,
            update.QualityTargetPercent,
            update.ProductionTargetUnitsPerMachineShift);

        return ServiceResult.Success(
            "Demonstration targets updated for this session. These are not official company targets.");
    }
}
