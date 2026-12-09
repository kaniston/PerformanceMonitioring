using PerformanceMonitoring.Data.Seed;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services.Interfaces;
using PerformanceMonitoring.Services.Validation;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Application service for machine master data. Controllers never query the
/// repository directly; validation, uniqueness and deletion rules live here.
/// </summary>
public sealed class MachineService : IMachineService
{
    private readonly IMachineRepository _machineRepository;
    private readonly IProductionRecordRepository _productionRepository;
    private readonly IDowntimeRecordRepository _downtimeRepository;
    private readonly ILogger<MachineService> _logger;

    public MachineService(
        IMachineRepository machineRepository,
        IProductionRecordRepository productionRepository,
        IDowntimeRecordRepository downtimeRepository,
        ILogger<MachineService> logger)
    {
        _machineRepository = machineRepository;
        _productionRepository = productionRepository;
        _downtimeRepository = downtimeRepository;
        _logger = logger;
    }

    public async Task<IReadOnlyList<Machine>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var machines = await _machineRepository.GetAllAsync(cancellationToken);
        return machines.OrderBy(machine => machine.MachineCode, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public Task<Machine?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
        _machineRepository.GetByIdAsync(id, cancellationToken);

    public async Task<ServiceResult> CreateAsync(
        MachineRequest request,
        CancellationToken cancellationToken = default)
    {
        var validation = ProductionDataValidator.ValidateMachine(
            request.MachineCode,
            request.MachineName,
            request.Department,
            request.ProductionLine,
            request.MachineType,
            request.PlannedProductionMinutes,
            request.IdealCycleTimeSeconds);

        if (!validation.IsValid)
        {
            return ServiceResult.Failure(
                "Please correct the highlighted machine fields.",
                validation.ToDictionary());
        }

        var code = request.MachineCode.Trim().ToUpperInvariant();
        var existing = await _machineRepository.GetByCodeAsync(code, cancellationToken);
        if (existing is not null)
        {
            return ServiceResult.Failure(
                "Please correct the highlighted machine fields.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["MachineCode"] = ["Machine code must be unique."]
                });
        }

        var now = DateTimeOffset.Now;
        var machine = new Machine
        {
            Id = $"mch-{Guid.NewGuid():N}",
            MachineCode = code,
            MachineName = request.MachineName.Trim(),
            Department = request.Department.Trim(),
            ProductionLine = request.ProductionLine.Trim(),
            MachineType = request.MachineType.Trim(),
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now,
            PlannedProductionMinutes = request.PlannedProductionMinutes,
            IdealCycleTimeSeconds = request.IdealCycleTimeSeconds
        };

        await _machineRepository.AddAsync(machine, cancellationToken);
        _logger.LogInformation("Created machine {MachineCode} ({MachineId}).", machine.MachineCode, machine.Id);

        return ServiceResult.Success($"Machine {machine.MachineCode} was added and is stored in Neon PostgreSQL.");
    }

    public async Task<ServiceResult> UpdateAsync(
        string id,
        MachineRequest request,
        CancellationToken cancellationToken = default)
    {
        var existing = await _machineRepository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return ServiceResult.Failure("The machine could not be found.");
        }

        var validation = ProductionDataValidator.ValidateMachine(
            request.MachineCode,
            request.MachineName,
            request.Department,
            request.ProductionLine,
            request.MachineType,
            request.PlannedProductionMinutes,
            request.IdealCycleTimeSeconds);

        if (!validation.IsValid)
        {
            return ServiceResult.Failure(
                "Please correct the highlighted machine fields.",
                validation.ToDictionary());
        }

        var code = request.MachineCode.Trim().ToUpperInvariant();
        var duplicate = await _machineRepository.GetByCodeAsync(code, cancellationToken);
        if (duplicate is not null && !string.Equals(duplicate.Id, id, StringComparison.OrdinalIgnoreCase))
        {
            return ServiceResult.Failure(
                "Please correct the highlighted machine fields.",
                new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
                {
                    ["MachineCode"] = ["Machine code must be unique."]
                });
        }

        var updated = new Machine
        {
            Id = existing.Id,
            MachineCode = code,
            MachineName = request.MachineName.Trim(),
            Department = request.Department.Trim(),
            ProductionLine = request.ProductionLine.Trim(),
            MachineType = request.MachineType.Trim(),
            IsActive = request.IsActive,
            CreatedAt = existing.CreatedAt,
            UpdatedAt = DateTimeOffset.Now,
            PlannedProductionMinutes = request.PlannedProductionMinutes,
            IdealCycleTimeSeconds = request.IdealCycleTimeSeconds
        };

        var replaced = await _machineRepository.UpdateAsync(updated, cancellationToken);
        if (!replaced)
        {
            return ServiceResult.Failure("The machine could not be updated.");
        }

        _logger.LogInformation("Updated machine {MachineCode} ({MachineId}).", updated.MachineCode, updated.Id);
        return ServiceResult.Success($"Machine {updated.MachineCode} was updated.");
    }

    public async Task<ServiceResult> SetActiveAsync(
        string id,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        var existing = await _machineRepository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return ServiceResult.Failure("The machine could not be found.");
        }

        var updated = new Machine
        {
            Id = existing.Id,
            MachineCode = existing.MachineCode,
            MachineName = existing.MachineName,
            Department = existing.Department,
            ProductionLine = existing.ProductionLine,
            MachineType = existing.MachineType,
            IsActive = isActive,
            CreatedAt = existing.CreatedAt,
            UpdatedAt = DateTimeOffset.Now,
            PlannedProductionMinutes = existing.PlannedProductionMinutes,
            IdealCycleTimeSeconds = existing.IdealCycleTimeSeconds
        };

        await _machineRepository.UpdateAsync(updated, cancellationToken);
        _logger.LogInformation(
            "Set machine {MachineCode} active state to {IsActive}.",
            updated.MachineCode,
            isActive);

        return ServiceResult.Success(
            $"Machine {updated.MachineCode} was {(isActive ? "activated" : "deactivated")}.");
    }

    public async Task<ServiceResult> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var existing = await _machineRepository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return ServiceResult.Failure("The machine could not be found.");
        }

        if (DemoMasterData.IsSeedMachine(existing.Id))
        {
            return ServiceResult.Failure(
                "Built-in demonstration machines cannot be deleted. Deactivate the asset instead.");
        }

        var productionCount = await _productionRepository.CountForMachineAsync(existing.Id, cancellationToken);
        var downtimeCount = await _downtimeRepository.CountForMachineAsync(existing.Id, cancellationToken);
        if (productionCount > 0 || downtimeCount > 0)
        {
            return ServiceResult.Failure(
                "This machine is associated with production or downtime records and cannot be deleted. Deactivate it instead.");
        }

        var removed = await _machineRepository.DeleteAsync(existing.Id, cancellationToken);
        if (!removed)
        {
            return ServiceResult.Failure("The machine could not be deleted.");
        }

        _logger.LogInformation("Deleted machine {MachineCode} ({MachineId}).", existing.MachineCode, existing.Id);
        return ServiceResult.Success($"Machine {existing.MachineCode} was deleted.");
    }

    public async Task<(int ProductionCount, int DowntimeCount)> GetRecordCountsAsync(
        string machineId,
        CancellationToken cancellationToken = default)
    {
        var productionCount = await _productionRepository.CountForMachineAsync(machineId, cancellationToken);
        var downtimeCount = await _downtimeRepository.CountForMachineAsync(machineId, cancellationToken);
        return (productionCount, downtimeCount);
    }

    public async Task<IReadOnlyList<ProductionRecord>> GetProductionRecordsAsync(
        string machineId,
        int count = 20,
        CancellationToken cancellationToken = default)
    {
        var records = await _productionRepository.GetAsync(machineId: machineId, cancellationToken: cancellationToken);
        return records
            .OrderByDescending(record => record.RecordedAt)
            .Take(Math.Max(0, count))
            .ToList();
    }

    public async Task<IReadOnlyList<DowntimeRecord>> GetDowntimeRecordsAsync(
        string machineId,
        int count = 20,
        CancellationToken cancellationToken = default)
    {
        var records = await _downtimeRepository.GetAsync(machineId: machineId, cancellationToken: cancellationToken);
        return records
            .OrderByDescending(record => record.OccurredAt)
            .Take(Math.Max(0, count))
            .ToList();
    }
}
