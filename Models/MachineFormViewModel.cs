using System.ComponentModel.DataAnnotations;

namespace PerformanceMonitoring.Models;

/// <summary>Form model used by the machine create and edit screens.</summary>
public sealed class MachineFormViewModel
{
    public string? Id { get; set; }

    [Required(ErrorMessage = "Machine code is required.")]
    [StringLength(20, MinimumLength = 2, ErrorMessage = "Machine code must be between 2 and 20 characters.")]
    [RegularExpression(@"^[A-Za-z0-9][A-Za-z0-9\-_]*$", ErrorMessage = "Use letters, numbers, hyphens and underscores only.")]
    [Display(Name = "Machine code")]
    public string MachineCode { get; set; } = "";

    [Required(ErrorMessage = "Machine name is required.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Machine name must be between 2 and 120 characters.")]
    [Display(Name = "Machine name")]
    public string MachineName { get; set; } = "";

    [Required(ErrorMessage = "Department is required.")]
    [StringLength(80, ErrorMessage = "Department cannot exceed 80 characters.")]
    [Display(Name = "Department")]
    public string Department { get; set; } = "";

    [Required(ErrorMessage = "Production line is required.")]
    [StringLength(80, ErrorMessage = "Production line cannot exceed 80 characters.")]
    [Display(Name = "Production line")]
    public string ProductionLine { get; set; } = "";

    [Required(ErrorMessage = "Machine type is required.")]
    [StringLength(80, ErrorMessage = "Machine type cannot exceed 80 characters.")]
    [Display(Name = "Machine type")]
    public string MachineType { get; set; } = "";

    [Display(Name = "Active")]
    public bool IsActive { get; set; } = true;

    [Range(1, 1440, ErrorMessage = "Planned production time must be between 1 and 1,440 minutes.")]
    [Display(Name = "Default planned time (min/shift)")]
    public int PlannedProductionMinutes { get; set; } = 480;

    [Range(0.01, 3600, ErrorMessage = "Ideal cycle time must be greater than zero.")]
    [Display(Name = "Ideal cycle time (seconds/unit)")]
    public double IdealCycleTimeSeconds { get; set; } = 8;

    public MachineRequest ToRequest() => new()
    {
        MachineCode = MachineCode,
        MachineName = MachineName,
        Department = Department,
        ProductionLine = ProductionLine,
        MachineType = MachineType,
        IsActive = IsActive,
        PlannedProductionMinutes = PlannedProductionMinutes,
        IdealCycleTimeSeconds = IdealCycleTimeSeconds
    };
}
