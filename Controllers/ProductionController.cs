using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Controllers;

/// <summary>
/// Production data entry. The controller only coordinates form state and the
/// application service; validation and persistence rules live in the service
/// and repository layers.
/// </summary>
public class ProductionController : Controller
{
    private readonly IProductionEntryService _productionService;
    private readonly IMachineService _machineService;
    private readonly IShiftService _shiftService;
    private readonly ILogger<ProductionController> _logger;

    public ProductionController(
        IProductionEntryService productionService,
        IMachineService machineService,
        IShiftService shiftService,
        ILogger<ProductionController> logger)
    {
        _productionService = productionService;
        _machineService = machineService;
        _shiftService = shiftService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var model = await BuildHistoryAsync(cancellationToken);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new ProductionEntryViewModel
        {
            ProductionDate = DateOnly.FromDateTime(DateTime.Today)
        };

        await PopulateOptionsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        ProductionEntryViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        var result = await _productionService.CreateAsync(model.ToRequest(), cancellationToken);
        if (!result.Succeeded)
        {
            AddErrors(result);
            await PopulateOptionsAsync(model, cancellationToken);
            return View(model);
        }

        _logger.LogInformation("Production entry accepted through the demonstration store.");

        TempData["SuccessMessage"] = result.Message;
        TempData["InfoMessage"] =
            "This record is held in the in-memory demonstration store and will be lost when the application restarts.";
        return RedirectToAction(nameof(Create));
    }

    private async Task<IReadOnlyList<ProductionHistoryItem>> BuildHistoryAsync(
        CancellationToken cancellationToken)
    {
        var records = await _productionService.GetRecentAsync(50, cancellationToken);
        if (records.Count == 0)
        {
            return [];
        }

        var machines = await _machineService.GetAllAsync(cancellationToken);
        var shifts = await _shiftService.GetActiveAsync(cancellationToken);
        var machineLookup = machines.ToDictionary(machine => machine.Id, StringComparer.OrdinalIgnoreCase);
        var shiftLookup = shifts.ToDictionary(shift => shift.Id, StringComparer.OrdinalIgnoreCase);

        return records
            .Where(record => machineLookup.ContainsKey(record.MachineId))
            .Select(record =>
            {
                var machine = machineLookup[record.MachineId];
                return new ProductionHistoryItem
                {
                    Record = record,
                    MachineCode = machine.MachineCode,
                    MachineName = machine.MachineName,
                    ShiftName = shiftLookup.TryGetValue(record.ShiftId, out var shift)
                        ? shift.ShiftName
                        : record.ShiftId
                };
            })
            .ToList();
    }

    private async Task PopulateOptionsAsync(
        ProductionEntryViewModel model,
        CancellationToken cancellationToken)
    {
        var machines = await _machineService.GetAllAsync(cancellationToken);
        var shifts = await _shiftService.GetActiveAsync(cancellationToken);

        model.MachineOptions = machines
            .Where(machine => machine.IsActive)
            .Select(machine => new SelectListItem(
                $"{machine.MachineCode} — {machine.MachineName}",
                machine.Id))
            .ToList();

        model.ShiftOptions = shifts
            .Select(shift => new SelectListItem(
                $"{shift.ShiftName} ({shift.Window})",
                shift.Id))
            .ToList();
    }

    private void AddErrors(ServiceResult result)
    {
        if (result.Errors.Count == 0)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return;
        }

        foreach (var (field, messages) in result.Errors)
        {
            foreach (var message in messages)
            {
                ModelState.AddModelError(field, message);
            }
        }
    }
}
