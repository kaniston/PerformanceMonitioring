using PerformanceMonitoring.Configuration;

namespace PerformanceMonitoring.Models;

/// <summary>Read-only system information shown on the Settings page.</summary>
public sealed class SystemInfoViewModel
{
    public string EnvironmentName { get; init; } = "";
    public bool IsDevelopment { get; init; }
    public string DotNetVersion { get; init; } = "";
    public string DatabaseDescription { get; init; } = "";
    public string DatabaseSource { get; init; } = "";
    public string AuthBaseUrl { get; init; } = "";
    public string CurrentUser { get; init; } = "";
}

/// <summary>Aggregate view model for the Settings page.</summary>
public sealed class SettingsPageViewModel
{
    public string ActiveSection { get; init; } = "plant";
    public required DashboardSettings Plant { get; init; }
    public required OeeSettings Oee { get; init; }
    public required AlertSettings Alerts { get; init; }
    public required DemoTargets Targets { get; init; }
    public required AlertRuleSet AlertRules { get; init; }
    public required SystemInfoViewModel SystemInfo { get; init; }
}
