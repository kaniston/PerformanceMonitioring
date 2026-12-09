using Npgsql;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Repositories.Implementations;

public sealed class NeonProductionRecordRepository(NpgsqlDataSource dataSource) : IProductionRecordRepository
{
    private const string Columns = """
        id, machine_id, production_date, shift_id, planned_production_time_minutes,
        operating_time_minutes, total_production_count, good_production_count,
        rejected_production_count, ideal_cycle_time_seconds, recorded_at, updated_at
        """;

    public async Task<IReadOnlyList<ProductionRecord>> GetAsync(
        DateOnly? productionDate = null,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default)
    {
        var (where, parameters) = BuildFilters(productionDate, null, null, shiftId, machineId);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT {Columns} FROM production_records{where} ORDER BY production_date DESC, recorded_at", connection);
        AddParameters(command, parameters);
        return await ReadRecordsAsync(command, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductionRecord>> GetRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default)
    {
        var (where, parameters) = BuildFilters(null, startDate, endDate, shiftId, machineId);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT {Columns} FROM production_records{where} ORDER BY production_date, shift_id, recorded_at", connection);
        AddParameters(command, parameters);
        return await ReadRecordsAsync(command, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductionRecord>> GetRecentAsync(
        int count,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT {Columns} FROM production_records ORDER BY recorded_at DESC LIMIT @count", connection);
        command.Parameters.AddWithValue("count", Math.Max(0, count));
        return await ReadRecordsAsync(command, cancellationToken);
    }

    public async Task<ProductionRecord?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT {Columns} FROM production_records WHERE id = @id", connection);
        command.Parameters.AddWithValue("id", id);
        var records = await ReadRecordsAsync(command, cancellationToken);
        return records.FirstOrDefault();
    }

    public async Task AddAsync(ProductionRecord record, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            INSERT INTO production_records (
                id, machine_id, production_date, shift_id, planned_production_time_minutes,
                operating_time_minutes, total_production_count, good_production_count,
                rejected_production_count, ideal_cycle_time_seconds, recorded_at, updated_at
            ) VALUES (
                @id, @machine_id, @production_date, @shift_id, @planned_production_time_minutes,
                @operating_time_minutes, @total_production_count, @good_production_count,
                @rejected_production_count, @ideal_cycle_time_seconds, @recorded_at, @updated_at
            )
            """, connection);
        command.Parameters.AddWithValue("id", record.Id);
        command.Parameters.AddWithValue("machine_id", record.MachineId);
        command.Parameters.AddWithValue("production_date", record.ProductionDate);
        command.Parameters.AddWithValue("shift_id", record.ShiftId);
        command.Parameters.AddWithValue("planned_production_time_minutes", record.PlannedProductionTimeMinutes);
        command.Parameters.AddWithValue("operating_time_minutes", record.OperatingTimeMinutes);
        command.Parameters.AddWithValue("total_production_count", record.TotalProductionCount);
        command.Parameters.AddWithValue("good_production_count", record.GoodProductionCount);
        command.Parameters.AddWithValue("rejected_production_count", record.RejectedProductionCount);
        command.Parameters.AddWithValue("ideal_cycle_time_seconds", record.IdealCycleTimeSeconds);
        command.Parameters.AddWithValue("recorded_at", record.RecordedAt);
        command.Parameters.AddWithValue("updated_at", record.UpdatedAt);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> ExistsAsync(
        string machineId,
        DateOnly productionDate,
        string shiftId,
        string? excludeRecordId = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            SELECT EXISTS (
                SELECT 1 FROM production_records
                WHERE lower(machine_id) = lower(@machine_id)
                  AND production_date = @production_date
                  AND lower(shift_id) = lower(@shift_id)
                  AND (@exclude_id IS NULL OR id <> @exclude_id)
            )
            """, connection);
        command.Parameters.AddWithValue("machine_id", machineId);
        command.Parameters.AddWithValue("production_date", productionDate);
        command.Parameters.AddWithValue("shift_id", shiftId);
        command.Parameters.AddWithValue("exclude_id", (object?)excludeRecordId ?? DBNull.Value);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken)
            ?? throw new InvalidOperationException("The production existence query returned no result."));
    }

    public async Task<bool> UpdateAsync(ProductionRecord record, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            UPDATE production_records SET
                machine_id = @machine_id,
                production_date = @production_date,
                shift_id = @shift_id,
                planned_production_time_minutes = @planned_production_time_minutes,
                operating_time_minutes = @operating_time_minutes,
                total_production_count = @total_production_count,
                good_production_count = @good_production_count,
                rejected_production_count = @rejected_production_count,
                ideal_cycle_time_seconds = @ideal_cycle_time_seconds,
                recorded_at = @recorded_at,
                updated_at = @updated_at
            WHERE id = @id
            """, connection);
        command.Parameters.AddWithValue("id", record.Id);
        command.Parameters.AddWithValue("machine_id", record.MachineId);
        command.Parameters.AddWithValue("production_date", record.ProductionDate);
        command.Parameters.AddWithValue("shift_id", record.ShiftId);
        command.Parameters.AddWithValue("planned_production_time_minutes", record.PlannedProductionTimeMinutes);
        command.Parameters.AddWithValue("operating_time_minutes", record.OperatingTimeMinutes);
        command.Parameters.AddWithValue("total_production_count", record.TotalProductionCount);
        command.Parameters.AddWithValue("good_production_count", record.GoodProductionCount);
        command.Parameters.AddWithValue("rejected_production_count", record.RejectedProductionCount);
        command.Parameters.AddWithValue("ideal_cycle_time_seconds", record.IdealCycleTimeSeconds);
        command.Parameters.AddWithValue("recorded_at", record.RecordedAt);
        command.Parameters.AddWithValue("updated_at", record.UpdatedAt);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<int> CountForMachineAsync(string machineId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM production_records WHERE lower(machine_id) = lower(@machine_id)", connection);
        command.Parameters.AddWithValue("machine_id", machineId);
        return Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static (string Where, Dictionary<string, object> Parameters) BuildFilters(
        DateOnly? productionDate,
        DateOnly? startDate,
        DateOnly? endDate,
        string? shiftId,
        string? machineId)
    {
        var filters = new List<string>();
        var parameters = new Dictionary<string, object>();
        if (productionDate.HasValue)
        {
            filters.Add("production_date = @production_date");
            parameters.Add("production_date", productionDate.Value);
        }

        if (startDate.HasValue && endDate.HasValue)
        {
            filters.Add("production_date >= @start_date AND production_date <= @end_date");
            parameters.Add("start_date", startDate.Value);
            parameters.Add("end_date", endDate.Value);
        }

        if (!string.IsNullOrWhiteSpace(shiftId))
        {
            filters.Add("lower(shift_id) = lower(@shift_id)");
            parameters.Add("shift_id", shiftId);
        }

        if (!string.IsNullOrWhiteSpace(machineId))
        {
            filters.Add("lower(machine_id) = lower(@machine_id)");
            parameters.Add("machine_id", machineId);
        }

        return (filters.Count == 0 ? "" : $" WHERE {string.Join(" AND ", filters)}", parameters);
    }

    private static void AddParameters(NpgsqlCommand command, Dictionary<string, object> parameters)
    {
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value);
        }
    }

    private static async Task<IReadOnlyList<ProductionRecord>> ReadRecordsAsync(
        NpgsqlCommand command,
        CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var records = new List<ProductionRecord>();
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(new ProductionRecord
            {
                Id = reader.GetString(0),
                MachineId = reader.GetString(1),
                ProductionDate = reader.GetFieldValue<DateOnly>(2),
                ShiftId = reader.GetString(3),
                PlannedProductionTimeMinutes = reader.GetInt32(4),
                OperatingTimeMinutes = reader.GetInt32(5),
                TotalProductionCount = reader.GetInt32(6),
                GoodProductionCount = reader.GetInt32(7),
                RejectedProductionCount = reader.GetInt32(8),
                IdealCycleTimeSeconds = reader.GetDouble(9),
                RecordedAt = reader.GetFieldValue<DateTimeOffset>(10),
                UpdatedAt = reader.GetFieldValue<DateTimeOffset>(11)
            });
        }

        return records;
    }
}
