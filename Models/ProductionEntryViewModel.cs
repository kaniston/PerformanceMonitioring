using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace PerformanceMonitoring.Models;

/// <summary>Form model for the production data entry screen.</summary>
public sealed class ProductionEntryViewModel
{
    /// <summary>Set only when editing an existing persisted record.</summary>
    public string? Id { get; set; }

    [Required(ErrorMessage = "Select a machine.")]
    [Display(Name = "Machine")]
    public string MachineId { get; set; } = "";

    [Required(ErrorMessage = "Select a production date.")]
    [DataType(DataType.Date)]
    [Display(Name = "Production date")]
    public DateOnly? ProductionDate { get; set; }

    [Required(ErrorMessage = "Select a shift.")]
    [Display(Name = "Shift")]
    public string ShiftId { get; set; } = "";

    [Required(ErrorMessage = "Planned production time is required.")]
    [Range(1, 1440, ErrorMessage = "Planned production time must be between 1 and 1,440 minutes.")]
    [Display(Name = "Planned production time (min)")]
    public int? PlannedProductionTimeMinutes { get; set; }

    [Required(ErrorMessage = "Operating time is required.")]
    [Range(0, 1440, ErrorMessage = "Operating time must be between 0 and 1,440 minutes.")]
    [Display(Name = "Operating time (min)")]
    public int? OperatingTimeMinutes { get; set; }

    [Required(ErrorMessage = "Ideal cycle time is required.")]
    [Range(0.01, 3600, ErrorMessage = "Ideal cycle time must be greater than zero.")]
    [Display(Name = "Ideal cycle time (seconds/unit)")]
    public double? IdealCycleTimeSeconds { get; set; }

    [Required(ErrorMessage = "Total production count is required.")]
    [Range(0, int.MaxValue, ErrorMessage = "Total production count cannot be negative.")]
    [Display(Name = "Total production count")]
    public int? TotalProductionCount { get; set; }

    [Required(ErrorMessage = "Good production count is required.")]
    [Range(0, int.MaxValue, ErrorMessage = "Good production count cannot be negative.")]
    [Display(Name = "Good production count")]
    public int? GoodProductionCount { get; set; }

    [Required(ErrorMessage = "Rejected production count is required.")]
    [Range(0, int.MaxValue, ErrorMessage = "Rejected production count cannot be negative.")]
    [Display(Name = "Rejected production count")]
    public int? RejectedProductionCount { get; set; }

    [Display(Name = "Active machines")]
    public IReadOnlyList<SelectListItem> MachineOptions { get; set; } = [];

    [Display(Name = "Active shifts")]
    public IReadOnlyList<SelectListItem> ShiftOptions { get; set; } = [];

    /// <summary>Populates the form from a persisted record for editing.</summary>
    public static ProductionEntryViewModel FromRecord(ProductionRecord record) => new()
    {
        Id = record.Id,
        MachineId = record.MachineId,
        ProductionDate = record.ProductionDate,
        ShiftId = record.ShiftId,
        PlannedProductionTimeMinutes = record.PlannedProductionTimeMinutes,
        OperatingTimeMinutes = record.OperatingTimeMinutes,
        IdealCycleTimeSeconds = record.IdealCycleTimeSeconds,
        TotalProductionCount = record.TotalProductionCount,
        GoodProductionCount = record.GoodProductionCount,
        RejectedProductionCount = record.RejectedProductionCount
    };

    public ProductionRecordRequest ToRequest() => new()
    {
        MachineId = MachineId,
        ProductionDate = ProductionDate ?? default,
        ShiftId = ShiftId,
        PlannedProductionTimeMinutes = PlannedProductionTimeMinutes ?? 0,
        OperatingTimeMinutes = OperatingTimeMinutes ?? 0,
        IdealCycleTimeSeconds = IdealCycleTimeSeconds ?? 0,
        TotalProductionCount = TotalProductionCount ?? 0,
        GoodProductionCount = GoodProductionCount ?? 0,
        RejectedProductionCount = RejectedProductionCount ?? 0
    };
}
