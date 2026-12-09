using System.Net.Sockets;
using Npgsql;
using NpgsqlTypes;
using PerformanceMonitoring.Data.Seed;

namespace PerformanceMonitoring.Data.Neon;

public static class NeonDatabase
{
    /// <summary>
    /// Builds the shared data source from settings that have already been validated, so
    /// an invalid connection URL fails during configuration instead of on first connect.
    /// </summary>
    public static NpgsqlDataSource CreateDataSource(NeonConnectionConfiguration configuration)
    {
        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = configuration.Host,
            Port = configuration.Port,
            Database = configuration.Database,
            Username = configuration.Username,
            Password = configuration.Password,
            SslMode = SslMode.VerifyFull,
            ChannelBinding = ChannelBinding.Require
        };

        return NpgsqlDataSource.Create(connectionString.ConnectionString);
    }

    /// <summary>
    /// Turns a connection failure into an actionable startup message that names the
    /// target host, the configuration source and the likely cause, without including the
    /// password or the complete connection string.
    /// </summary>
    public static string BuildStartupFailureMessage(
        NeonConnectionConfiguration configuration,
        Exception exception)
    {
        var reason = IsNameResolutionFailure(exception)
            ? "The host name does not resolve, so no server answered. The Neon endpoint may be " +
              "paused, deleted or renamed, or the host in the URL may be stale."
            : "The host name resolved but the connection attempt failed.";

        return $"""
            Neon PostgreSQL is not reachable at {configuration.Describe()}.
            Configuration source: {configuration.Source}.
            {reason}
            Fix: copy the current pooled connection URL for the branch from the Neon console,
            or run `neon link` / `neon env pull`, and write it to the git-ignored .env.local
            file. If {NeonConnectionConfiguration.VariableName} is also set in your shell or
            IDE environment, it takes precedence over .env.local, so remove the stale value.
            The password is not shown in this message.
            """;
    }

    private static bool IsNameResolutionFailure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is SocketException
                {
                    SocketErrorCode: SocketError.HostNotFound
                        or SocketError.NoData
                        or SocketError.TryAgain
                })
            {
                return true;
            }
        }

        return false;
    }
}

public sealed class NeonDatabaseInitializer(NpgsqlDataSource dataSource)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS machines (
                id text PRIMARY KEY,
                machine_code text NOT NULL UNIQUE,
                machine_name text NOT NULL,
                department text NOT NULL,
                production_line text NOT NULL,
                machine_type text NOT NULL,
                is_active boolean NOT NULL,
                created_at timestamptz NOT NULL,
                updated_at timestamptz NOT NULL,
                planned_production_minutes integer NOT NULL,
                ideal_cycle_time_seconds double precision NOT NULL
            );
            CREATE TABLE IF NOT EXISTS shifts (
                id text PRIMARY KEY,
                shift_code text NOT NULL UNIQUE,
                shift_name text NOT NULL UNIQUE,
                start_time time NOT NULL,
                end_time time NOT NULL,
                is_active boolean NOT NULL
            );
            CREATE TABLE IF NOT EXISTS production_records (
                id text PRIMARY KEY,
                machine_id text NOT NULL REFERENCES machines(id) ON DELETE RESTRICT,
                production_date date NOT NULL,
                shift_id text NOT NULL REFERENCES shifts(id) ON DELETE RESTRICT,
                planned_production_time_minutes integer NOT NULL,
                operating_time_minutes integer NOT NULL,
                total_production_count integer NOT NULL,
                good_production_count integer NOT NULL,
                rejected_production_count integer NOT NULL,
                ideal_cycle_time_seconds double precision NOT NULL,
                recorded_at timestamptz NOT NULL,
                updated_at timestamptz NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_production_records_date_shift_machine
                ON production_records (production_date, shift_id, machine_id);
            CREATE INDEX IF NOT EXISTS ix_production_records_recorded_at
                ON production_records (recorded_at DESC);
            CREATE TABLE IF NOT EXISTS downtime_records (
                id text PRIMARY KEY,
                machine_id text NOT NULL REFERENCES machines(id) ON DELETE RESTRICT,
                shift_id text NOT NULL REFERENCES shifts(id) ON DELETE RESTRICT,
                production_date date NOT NULL,
                occurred_at timestamptz NOT NULL,
                start_time time NOT NULL,
                end_time time NOT NULL,
                category text NOT NULL,
                duration_minutes integer NOT NULL,
                reason text,
                remarks text,
                recorded_at timestamptz NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_downtime_records_date_shift_machine
                ON downtime_records (production_date, shift_id, machine_id);
            CREATE INDEX IF NOT EXISTS ix_downtime_records_recorded_at
                ON downtime_records (recorded_at DESC);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);

        foreach (var machine in DemoMasterData.CreateMachines())
        {
            await using var seed = connection.CreateCommand();
            seed.Transaction = transaction;
            seed.CommandText = """
                INSERT INTO machines (
                    id, machine_code, machine_name, department, production_line,
                    machine_type, is_active, created_at, updated_at,
                    planned_production_minutes, ideal_cycle_time_seconds
                ) VALUES (
                    @id, @machine_code, @machine_name, @department, @production_line,
                    @machine_type, @is_active, @created_at, @updated_at,
                    @planned_production_minutes, @ideal_cycle_time_seconds
                ) ON CONFLICT (id) DO NOTHING;
                """;
            seed.Parameters.AddWithValue("id", machine.Id);
            seed.Parameters.AddWithValue("machine_code", machine.MachineCode);
            seed.Parameters.AddWithValue("machine_name", machine.MachineName);
            seed.Parameters.AddWithValue("department", machine.Department);
            seed.Parameters.AddWithValue("production_line", machine.ProductionLine);
            seed.Parameters.AddWithValue("machine_type", machine.MachineType);
            seed.Parameters.AddWithValue("is_active", machine.IsActive);
            seed.Parameters.AddWithValue("created_at", machine.CreatedAt);
            seed.Parameters.AddWithValue("updated_at", machine.UpdatedAt);
            seed.Parameters.AddWithValue("planned_production_minutes", machine.PlannedProductionMinutes);
            seed.Parameters.AddWithValue("ideal_cycle_time_seconds", machine.IdealCycleTimeSeconds);
            await seed.ExecuteNonQueryAsync(cancellationToken);
        }

        foreach (var shift in DemoMasterData.CreateShifts())
        {
            await using var seed = connection.CreateCommand();
            seed.Transaction = transaction;
            seed.CommandText = """
                INSERT INTO shifts (id, shift_code, shift_name, start_time, end_time, is_active)
                VALUES (@id, @shift_code, @shift_name, @start_time, @end_time, @is_active)
                ON CONFLICT (id) DO NOTHING;
                """;
            seed.Parameters.AddWithValue("id", shift.Id);
            seed.Parameters.AddWithValue("shift_code", shift.ShiftCode);
            seed.Parameters.AddWithValue("shift_name", shift.ShiftName);
            seed.Parameters.AddWithValue("start_time", NpgsqlDbType.Time, shift.StartTime);
            seed.Parameters.AddWithValue("end_time", NpgsqlDbType.Time, shift.EndTime);
            seed.Parameters.AddWithValue("is_active", shift.IsActive);
            await seed.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
