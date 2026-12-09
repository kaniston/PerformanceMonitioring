using Npgsql;
using NpgsqlTypes;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Repositories.Implementations;

public sealed class NeonDowntimeRecordRepository(NpgsqlDataSource dataSource) : IDowntimeRecordRepository
{
    private const string Columns = """
        id, machine_id, shift_id, production_date, occurred_at, start_time, end_time,
        category, duration_minutes, reason, remarks, recorded_at
        """;

    public async Task<IReadOnlyList<DowntimeRecord>> GetAsync(
        DateOnly? productionDate = null,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default)
    {
        var (where, parameters) = BuildFilters(productionDate, null, null, shiftId, machineId);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT {Columns} FROM downtime_records{where} ORDER BY production_date DESC, start_time", connection);
        AddParameters(command, parameters);
        return await ReadRecordsAsync(command, cancellationToken);
    }

    public async Task<IReadOnlyList<DowntimeRecord>> GetRangeAsync(
        DateOnly startDate,
        DateOnly endDate,
        string? shiftId = null,
        string? machineId = null,
        CancellationToken cancellationToken = default)
    {
        var (where, parameters) = BuildFilters(null, startDate, endDate, shiftId, machineId);
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT {Columns} FROM downtime_records{where} ORDER BY production_date, shift_id, start_time", connection);
        AddParameters(command, parameters);
        return await ReadRecordsAsync(command, cancellationToken);
    }

    public async Task<IReadOnlyList<DowntimeRecord>> GetRecentAsync(
        int count,
        CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT {Columns} FROM downtime_records ORDER BY recorded_at DESC LIMIT @count", connection);
        command.Parameters.AddWithValue("count", Math.Max(0, count));
        return await ReadRecordsAsync(command, cancellationToken);
    }

    public async Task AddAsync(DowntimeRecord record, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            INSERT INTO downtime_records (
                id, machine_id, shift_id, production_date, occurred_at, start_time, end_time,
                category, duration_minutes, reason, remarks, recorded_at
            ) VALUES (
                @id, @machine_id, @shift_id, @production_date, @occurred_at, @start_time, @end_time,
                @category, @duration_minutes, @reason, @remarks, @recorded_at
            )
            """, connection);
        command.Parameters.AddWithValue("id", record.Id);
        command.Parameters.AddWithValue("machine_id", record.MachineId);
        command.Parameters.AddWithValue("shift_id", record.ShiftId);
        command.Parameters.AddWithValue("production_date", record.ProductionDate);
        command.Parameters.AddWithValue("occurred_at", record.OccurredAt);
        command.Parameters.AddWithValue("start_time", NpgsqlDbType.Time, record.StartTime);
        command.Parameters.AddWithValue("end_time", NpgsqlDbType.Time, record.EndTime);
        command.Parameters.AddWithValue("category", record.Category.ToString());
        command.Parameters.AddWithValue("duration_minutes", record.DurationMinutes);
        command.Parameters.Add("reason", NpgsqlDbType.Text).Value = (object?)record.Reason ?? DBNull.Value;
        command.Parameters.Add("remarks", NpgsqlDbType.Text).Value = (object?)record.Remarks ?? DBNull.Value;
        command.Parameters.AddWithValue("recorded_at", record.RecordedAt);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> OverlapsAsync(
        string machineId,
        DateOnly productionDate,
        string shiftId,
        TimeOnly startTime,
        TimeOnly endTime,
        CancellationToken cancellationToken = default)
    {
        var records = await GetAsync(productionDate, shiftId, machineId, cancellationToken);
        var requestedStart = ToMinuteOfDay(startTime);
        var requestedEnd = ToMinuteOfDay(endTime);
        if (requestedEnd <= requestedStart)
        {
            requestedEnd += 24 * 60;
        }

        return records.Any(record =>
        {
            var existingStart = ToMinuteOfDay(record.StartTime);
            var existingEnd = ToMinuteOfDay(record.EndTime);
            if (existingEnd <= existingStart)
            {
                existingEnd += 24 * 60;
            }

            return requestedStart < existingEnd && existingStart < requestedEnd;
        });
    }

    public async Task<int> CountForMachineAsync(string machineId, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM downtime_records WHERE lower(machine_id) = lower(@machine_id)", connection);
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

    private static async Task<IReadOnlyList<DowntimeRecord>> ReadRecordsAsync(
        NpgsqlCommand command,
        CancellationToken cancellationToken)
    {
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var records = new List<DowntimeRecord>();
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(new DowntimeRecord
            {
                Id = reader.GetString(0),
                MachineId = reader.GetString(1),
                ShiftId = reader.GetString(2),
                ProductionDate = reader.GetFieldValue<DateOnly>(3),
                OccurredAt = reader.GetFieldValue<DateTimeOffset>(4),
                StartTime = reader.GetFieldValue<TimeOnly>(5),
                EndTime = reader.GetFieldValue<TimeOnly>(6),
                Category = Enum.Parse<DowntimeCategory>(reader.GetString(7), ignoreCase: false),
                DurationMinutes = reader.GetInt32(8),
                Reason = reader.IsDBNull(9) ? null : reader.GetString(9),
                Remarks = reader.IsDBNull(10) ? null : reader.GetString(10),
                RecordedAt = reader.GetFieldValue<DateTimeOffset>(11)
            });
        }

        return records;
    }

    private static int ToMinuteOfDay(TimeOnly value) => value.Hour * 60 + value.Minute;
}
