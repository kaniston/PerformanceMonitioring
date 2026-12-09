using Npgsql;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Repositories.Implementations;

public sealed class NeonShiftRepository(NpgsqlDataSource dataSource) : IShiftRepository
{
    public async Task<IReadOnlyList<Shift>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            SELECT id, shift_code, shift_name, start_time, end_time, is_active
            FROM shifts
            ORDER BY id
            """, connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var shifts = new List<Shift>();
        while (await reader.ReadAsync(cancellationToken))
        {
            shifts.Add(ReadShift(reader));
        }

        return shifts;
    }

    public async Task<Shift?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            SELECT id, shift_code, shift_name, start_time, end_time, is_active
            FROM shifts
            WHERE lower(id) = lower(@id)
            """, connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadShift(reader) : null;
    }

    public async Task<Shift?> GetByNameAsync(string shiftName, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            SELECT id, shift_code, shift_name, start_time, end_time, is_active
            FROM shifts
            WHERE lower(shift_name) = lower(@shift_name)
            """, connection);
        command.Parameters.AddWithValue("shift_name", shiftName);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadShift(reader) : null;
    }

    private static Shift ReadShift(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetString(0),
        ShiftCode = reader.GetString(1),
        ShiftName = reader.GetString(2),
        StartTime = reader.GetFieldValue<TimeOnly>(3),
        EndTime = reader.GetFieldValue<TimeOnly>(4),
        IsActive = reader.GetBoolean(5)
    };
}
