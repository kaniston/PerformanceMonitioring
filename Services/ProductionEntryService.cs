using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;
using PerformanceMonitoring.Services.Interfaces;
using PerformanceMonitoring.Services.Validation;

namespace PerformanceMonitoring.Services;

/// <summary>
/// Validates and stores production records. The current implementation writes to
/// the in-memory demonstration store; a database repository can replace it without
/// changing this contract or the controller.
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
            cancellationToken);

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

        await _productionRepository.AddAsync(record, cancellationToken);

        _logger.LogInformation(
            "Created demonstration production record for machine {MachineCode}, {ProductionDate}, shift {ShiftId}.",
            machine.MachineCode,
            record.ProductionDate,
            record.ShiftId);

        return ServiceResult.Success(
            $"Production record saved to the in-memory demonstration store for {machine.MachineCode} on {record.ProductionDate:dd MMM yyyy}.");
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
