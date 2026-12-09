using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace PerformanceMonitoring.Models;

/// <summary>Form model for the downtime entry screen.</summary>
public sealed class DowntimeEntryViewModel
{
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

    [Required(ErrorMessage = "Select a downtime category.")]
    [Display(Name = "Downtime category")]
    public DowntimeCategory? Category { get; set; }

    [Required(ErrorMessage = "Start time is required.")]
    [DataType(DataType.Time)]
    [Display(Name = "Start time")]
    public TimeOnly? StartTime { get; set; }

    [Required(ErrorMessage = "End time is required.")]
    [DataType(DataType.Time)]
    [Display(Name = "End time")]
    public TimeOnly? EndTime { get; set; }

    [StringLength(200, ErrorMessage = "Reason cannot exceed 200 characters.")]
    [Display(Name = "Reason")]
    public string? Reason { get; set; }

    [StringLength(500, ErrorMessage = "Remarks cannot exceed 500 characters.")]
    [Display(Name = "Remarks")]
    public string? Remarks { get; set; }

    public IReadOnlyList<SelectListItem> MachineOptions { get; set; } = [];
    public IReadOnlyList<SelectListItem> ShiftOptions { get; set; } = [];
    public IReadOnlyList<SelectListItem> CategoryOptions { get; set; } = [];

    public DowntimeRecordRequest ToRequest() => new()
    {
        MachineId = MachineId,
        ProductionDate = ProductionDate ?? default,
        ShiftId = ShiftId,
        Category = Category ?? DowntimeCategory.MachineBreakdown,
        StartTime = StartTime ?? default,
        EndTime = EndTime ?? default,
        Reason = Reason,
        Remarks = Remarks
    };
}
