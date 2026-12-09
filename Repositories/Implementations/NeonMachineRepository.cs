using Npgsql;
using PerformanceMonitoring.Models;
using PerformanceMonitoring.Repositories.Interfaces;

namespace PerformanceMonitoring.Repositories.Implementations;

public sealed class NeonMachineRepository(NpgsqlDataSource dataSource) : IMachineRepository
{
    private const string Columns = """
        id, machine_code, machine_name, department, production_line, machine_type,
        is_active, created_at, updated_at, planned_production_minutes, ideal_cycle_time_seconds
        """;

    public async Task<IReadOnlyList<Machine>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand($"SELECT {Columns} FROM machines ORDER BY machine_code", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var machines = new List<Machine>();
        while (await reader.ReadAsync(cancellationToken))
        {
            machines.Add(ReadMachine(reader));
        }

        return machines;
    }

    public async Task<Machine?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT {Columns} FROM machines WHERE lower(id) = lower(@id)", connection);
        command.Parameters.AddWithValue("id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadMachine(reader) : null;
    }

    public async Task<Machine?> GetByCodeAsync(string machineCode, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand(
            $"SELECT {Columns} FROM machines WHERE lower(machine_code) = lower(@machine_code)", connection);
        command.Parameters.AddWithValue("machine_code", machineCode);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadMachine(reader) : null;
    }

    public async Task AddAsync(Machine machine, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            INSERT INTO machines (
                id, machine_code, machine_name, department, production_line, machine_type,
                is_active, created_at, updated_at, planned_production_minutes, ideal_cycle_time_seconds
            ) VALUES (
                @id, @machine_code, @machine_name, @department, @production_line, @machine_type,
                @is_active, @created_at, @updated_at, @planned_production_minutes, @ideal_cycle_time_seconds
            )
            """, connection);
        AddParameters(command, machine);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> UpdateAsync(Machine machine, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("""
            UPDATE machines SET
                machine_code = @machine_code,
                machine_name = @machine_name,
                department = @department,
                production_line = @production_line,
                machine_type = @machine_type,
                is_active = @is_active,
                updated_at = @updated_at,
                planned_production_minutes = @planned_production_minutes,
                ideal_cycle_time_seconds = @ideal_cycle_time_seconds
            WHERE lower(id) = lower(@id)
            """, connection);
        AddParameters(command, machine);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var command = new NpgsqlCommand("DELETE FROM machines WHERE lower(id) = lower(@id)", connection);
        command.Parameters.AddWithValue("id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static void AddParameters(NpgsqlCommand command, Machine machine)
    {
        command.Parameters.AddWithValue("id", machine.Id);
        command.Parameters.AddWithValue("machine_code", machine.MachineCode);
        command.Parameters.AddWithValue("machine_name", machine.MachineName);
        command.Parameters.AddWithValue("department", machine.Department);
        command.Parameters.AddWithValue("production_line", machine.ProductionLine);
        command.Parameters.AddWithValue("machine_type", machine.MachineType);
        command.Parameters.AddWithValue("is_active", machine.IsActive);
        command.Parameters.AddWithValue("created_at", machine.CreatedAt);
        command.Parameters.AddWithValue("updated_at", machine.UpdatedAt);
        command.Parameters.AddWithValue("planned_production_minutes", machine.PlannedProductionMinutes);
        command.Parameters.AddWithValue("ideal_cycle_time_seconds", machine.IdealCycleTimeSeconds);
    }

    private static Machine ReadMachine(NpgsqlDataReader reader) => new()
    {
        Id = reader.GetString(0),
        MachineCode = reader.GetString(1),
        MachineName = reader.GetString(2),
        Department = reader.GetString(3),
        ProductionLine = reader.GetString(4),
        MachineType = reader.GetString(5),
        IsActive = reader.GetBoolean(6),
        CreatedAt = reader.GetFieldValue<DateTimeOffset>(7),
        UpdatedAt = reader.GetFieldValue<DateTimeOffset>(8),
        PlannedProductionMinutes = reader.GetInt32(9),
        IdealCycleTimeSeconds = reader.GetDouble(10)
    };
}
