namespace PerformanceMonitoring.Models;

/// <summary>
/// A production asset in the demo plant. All machine data in this project is fictional.
/// The richer Day 3 properties prepare the model for a future database provider while
/// the Day 1/2 compatibility aliases keep existing views and services working.
/// </summary>
public sealed class Machine
{
    /// <summary>Stable internal identifier used to relate production and downtime records.</summary>
    public required string Id { get; init; }

    /// <summary>Unique asset code shown in the UI (for example, ASM-01).</summary>
    public required string MachineCode { get; init; }

    public required string MachineName { get; init; }

    /// <summary>Plant department or area to which the asset belongs.</summary>
    public string Department { get; init; } = "";

    /// <summary>Production line the asset belongs to.</summary>
    public string ProductionLine { get; init; } = "";

    /// <summary>Asset category, for example Assembly or Inspection.</summary>
    public string MachineType { get; init; } = "Production";

    public bool IsActive { get; init; } = true;

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset UpdatedAt { get; init; }

    /// <summary>Default scheduled production minutes for a shift on this asset.</summary>
    public int PlannedProductionMinutes { get; init; }

    /// <summary>Ideal seconds required to produce one good unit.</summary>
    public double IdealCycleTimeSeconds { get; init; }

    // Day 1/2 compatibility aliases. Existing Razor views and services read these
    // names; new code should prefer the explicit Machine* properties.
    public string Code => MachineCode;
    public string Name => MachineName;
    public string Area => Department;
}
