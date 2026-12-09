using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services.Interfaces;
using PerformanceMonitoring.Services.Validation;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Validates and stores production records through the repository abstraction. In the
/// running application the repository is the Npgsql implementation, so accepted records
/// are persisted in Neon PostgreSQL and survive application restarts.
/// </summary>
public sealed class ProductionEntryService : IProductionEntryService
{
    private readonly IProductionRecordRepository _productionRepository;
    private readonly IMachineRepository _machineRepository;
    private readonly IShiftRepository _shiftRepository;
    private readonly ILogger<ProductionEntryService> _logger;

    public ProductionEntryService(
        IProductionRecordRepository productionRepository,
        IMachineRepository machineRepository,
        IShiftRepository shiftRepository,
        ILogger<ProductionEntryService> logger)
    {
        _productionRepository = productionRepository;
        _machineRepository = machineRepository;
        _shiftRepository = shiftRepository;
        _logger = logger;
    }

    public async Task<ServiceResult> CreateAsync(
        ProductionRecordRequest request,
        CancellationToken cancellationToken = default)
    {
        var machine = await _machineRepository.GetByIdAsync(request.MachineId, cancellationToken);
        var shift = await _shiftRepository.GetByIdAsync(request.ShiftId, cancellationToken);

        var validation = ProductionDataValidator.ValidateProductionRecord(
            machine,
            shift,
            request.ProductionDate,
            request.PlannedProductionTimeMinutes,
            request.OperatingTimeMinutes,
            request.IdealCycleTimeSeconds,
            request.TotalProductionCount,
            request.GoodProductionCount,
            request.RejectedProductionCount,
            DateOnly.FromDateTime(DateTime.Today));

        if (!validation.IsValid)
        {
            return ServiceResult.Failure(
                "Please correct the highlighted production fields.",
                validation.ToDictionary());
        }

        var duplicate = await _productionRepository.ExistsAsync(
            request.MachineId,
            request.ProductionDate,
            request.ShiftId,
            cancellationToken: cancellationToken);

        if (duplicate)
        {
            return ServiceResult.Failure(
                "A production record already exists for this machine, date and shift. Duplicate submissions are not allowed.");
        }

        var now = DateTimeOffset.Now;
        var record = new ProductionRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            MachineId = machine!.Id,
            ProductionDate = request.ProductionDate,
            ShiftId = shift!.Id,
            PlannedProductionTimeMinutes = request.PlannedProductionTimeMinutes,
            OperatingTimeMinutes = request.OperatingTimeMinutes,
            IdealCycleTimeSeconds = request.IdealCycleTimeSeconds,
            TotalProductionCount = request.TotalProductionCount,
            GoodProductionCount = request.GoodProductionCount,
            RejectedProductionCount = request.RejectedProductionCount,
            RecordedAt = ToOffset(request.ProductionDate, shift.StartTime),
            UpdatedAt = now
        };

        try
        {
            await _productionRepository.AddAsync(record, cancellationToken);
        }
        catch (Npgsql.NpgsqlException)
        {
            _logger.LogError(
                "The production record for machine {MachineCode}, {ProductionDate}, shift {ShiftId} could not be stored.",
                machine.MachineCode,
                record.ProductionDate,
                record.ShiftId);
            throw;
        }

        _logger.LogInformation(
            "Created production record {RecordId} for machine {MachineCode}, {ProductionDate}, shift {ShiftId}.",
            record.Id,
            machine.MachineCode,
            record.ProductionDate,
            record.ShiftId);

        return ServiceResult.Success(
            $"Production record saved for {machine.MachineCode} on {record.ProductionDate:dd MMM yyyy}. It is stored in Neon PostgreSQL.");
    }

    public Task<ProductionRecord?> GetByIdAsync(
        string id,
        CancellationToken cancellationToken = default) =>
        _productionRepository.GetByIdAsync(id, cancellationToken);

    public async Task<ServiceResult> UpdateAsync(
        string id,
        ProductionRecordRequest request,
        CancellationToken cancellationToken = default)
    {
        var existing = await _productionRepository.GetByIdAsync(id, cancellationToken);
        if (existing is null)
        {
            return ServiceResult.Failure("The production record could not be found.");
        }

        var machine = await _machineRepository.GetByIdAsync(request.MachineId, cancellationToken);
        var shift = await _shiftRepository.GetByIdAsync(request.ShiftId, cancellationToken);

        var validation = ProductionDataValidator.ValidateProductionRecord(
            machine,
            shift,
            request.ProductionDate,
            request.PlannedProductionTimeMinutes,
            request.OperatingTimeMinutes,
            request.IdealCycleTimeSeconds,
            request.TotalProductionCount,
            request.GoodProductionCount,
            request.RejectedProductionCount,
            DateOnly.FromDateTime(DateTime.Today));

        if (!validation.IsValid)
        {
            return ServiceResult.Failure(
                "Please correct the highlighted production fields.",
                validation.ToDictionary());
        }

        var duplicate = await _productionRepository.ExistsAsync(
            request.MachineId,
            request.ProductionDate,
            request.ShiftId,
            existing.Id,
            cancellationToken);

        if (duplicate)
        {
            return ServiceResult.Failure(
                "Another production record already exists for this machine, date and shift. Duplicate records are not allowed.");
        }

        var updated = new ProductionRecord
        {
            Id = existing.Id,
            MachineId = machine!.Id,
            ProductionDate = request.ProductionDate,
            ShiftId = shift!.Id,
            PlannedProductionTimeMinutes = request.PlannedProductionTimeMinutes,
            OperatingTimeMinutes = request.OperatingTimeMinutes,
            IdealCycleTimeSeconds = request.IdealCycleTimeSeconds,
            TotalProductionCount = request.TotalProductionCount,
            GoodProductionCount = request.GoodProductionCount,
            RejectedProductionCount = request.RejectedProductionCount,
            RecordedAt = existing.RecordedAt,
            UpdatedAt = DateTimeOffset.Now
        };

        if (!await _productionRepository.UpdateAsync(updated, cancellationToken))
        {
            return ServiceResult.Failure("The production record could not be updated. It may have been removed.");
        }

        _logger.LogInformation(
            "Updated production record {RecordId} for machine {MachineCode}, {ProductionDate}, shift {ShiftId}.",
            updated.Id,
            machine.MachineCode,
            updated.ProductionDate,
            updated.ShiftId);

        return ServiceResult.Success(
            $"Production record updated for {machine.MachineCode} on {updated.ProductionDate:dd MMM yyyy}.");
    }

    public Task<IReadOnlyList<ProductionRecord>> GetRecentAsync(
        int count = 25,
        CancellationToken cancellationToken = default) =>
        _productionRepository.GetRecentAsync(count, cancellationToken);

    public async Task<IReadOnlyList<ProductionRecord>> GetForMachineAsync(
        string machineId,
        int count = 20,
        CancellationToken cancellationToken = default)
    {
        var records = await _productionRepository.GetAsync(machineId: machineId, cancellationToken: cancellationToken);
        return records
            .OrderByDescending(record => record.ProductionDate)
            .ThenBy(record => record.ShiftId, StringComparer.OrdinalIgnoreCase)
            .Take(Math.Max(0, count))
            .ToList();
    }

    private static DateTimeOffset ToOffset(DateOnly date, TimeOnly time)
    {
        var local = date.ToDateTime(time);
        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
    }
}
