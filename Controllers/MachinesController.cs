using Microsoft.AspNetCore.Mvc;
using PerformanceMonitoring.Data.Seed;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Services.Interfaces;

namespace PerformanceMonitoring.Controllers;

/// <summary>
/// Machine master-data management: list, inspect, create, edit, activate and
/// (when safe) delete. Business rules are enforced by <see cref="IMachineService"/>.
/// </summary>
public class MachinesController : Controller
{
    private readonly IMachineService _machineService;
    private readonly IShiftService _shiftService;
    private readonly ILogger<MachinesController> _logger;

    public MachinesController(
        IMachineService machineService,
        IShiftService shiftService,
        ILogger<MachinesController> logger)
    {
        _machineService = machineService;
        _shiftService = shiftService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var machines = await _machineService.GetAllAsync(cancellationToken);
        var items = new List<MachineListItem>(machines.Count);

        foreach (var machine in machines)
        {
            var production = await _machineService.GetProductionRecordsAsync(
                machine.Id,
                int.MaxValue,
                cancellationToken);
            var downtime = await _machineService.GetDowntimeRecordsAsync(
                machine.Id,
                int.MaxValue,
                cancellationToken);

            items.Add(new MachineListItem
            {
                Machine = machine,
                ProductionRecordCount = production.Count,
                DowntimeRecordCount = downtime.Count,
                IsSeeded = DemoMasterData.IsSeedMachine(machine.Id)
            });
        }

        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Details(string id, CancellationToken cancellationToken)
    {
        var machine = await _machineService.GetByIdAsync(id, cancellationToken);
        if (machine is null)
        {
            return MachineNotFound(id);
        }

        var production = await _machineService.GetProductionRecordsAsync(id, 20, cancellationToken);
        var downtime = await _machineService.GetDowntimeRecordsAsync(id, 20, cancellationToken);
        var shifts = await _shiftService.GetActiveAsync(cancellationToken);

        return View(new MachineDetailsPageViewModel
        {
            Machine = machine,
            ProductionRecords = production,
            DowntimeRecords = downtime,
            ShiftNames = shifts.ToDictionary(
                shift => shift.Id,
                shift => shift.ShiftName,
                StringComparer.OrdinalIgnoreCase),
            IsSeeded = DemoMasterData.IsSeedMachine(machine.Id)
        });
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View(new MachineFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        MachineFormViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _machineService.CreateAsync(model.ToRequest(), cancellationToken);
        if (!result.Succeeded)
        {
            AddErrors(result);
            return View(model);
        }

        _logger.LogInformation("Machine created through the demonstration store.");
        TempData["SuccessMessage"] = result.Message;
        TempData["InfoMessage"] =
            "Machine master data is held in the in-memory demonstration store and is not persistent.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id, CancellationToken cancellationToken)
    {
        var machine = await _machineService.GetByIdAsync(id, cancellationToken);
        if (machine is null)
        {
            return MachineNotFound(id);
        }

        return View(ToForm(machine));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        string id,
        MachineFormViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            model.Id = id;
            return View(model);
        }

        var result = await _machineService.UpdateAsync(id, model.ToRequest(), cancellationToken);
        if (!result.Succeeded)
        {
            model.Id = id;
            AddErrors(result);
            return View(model);
        }

        _logger.LogInformation("Machine {MachineId} updated through the demonstration store.", id);
        TempData["SuccessMessage"] = result.Message;
        TempData["InfoMessage"] =
            "Machine master data is held in the in-memory demonstration store and is not persistent.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetActive(
        string id,
        bool isActive,
        CancellationToken cancellationToken)
    {
        var result = await _machineService.SetActiveAsync(id, isActive, cancellationToken);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        var result = await _machineService.DeleteAsync(id, cancellationToken);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    private IActionResult MachineNotFound(string id)
    {
        _logger.LogWarning("Machine {MachineId} was not found for management view.", id);
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("Error", new ErrorViewModel
        {
            RequestId = HttpContext.TraceIdentifier,
            Message = $"Machine '{id}' could not be found in the demonstration store."
        });
    }

    private static MachineFormViewModel ToForm(Machine machine) => new()
    {
        Id = machine.Id,
        MachineCode = machine.MachineCode,
        MachineName = machine.MachineName,
        Department = machine.Department,
        ProductionLine = machine.ProductionLine,
        MachineType = machine.MachineType,
        IsActive = machine.IsActive,
        PlannedProductionMinutes = machine.PlannedProductionMinutes,
        IdealCycleTimeSeconds = machine.IdealCycleTimeSeconds
    };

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
