# Database schema

All facts below were verified against the configured Neon PostgreSQL database
(PostgreSQL 18.7) on 9 December 2026 with read-only catalog queries.

## Provider and connection

| Item | Value |
|---|---|
| Provider | Neon PostgreSQL |
| Driver | Npgsql 11.0.0 |
| Connection URL | `DATABASE_URL` (pooled Neon URL) |
| SSL | `SslMode=VerifyFull` with `ChannelBinding=Require` |
| Schema creation | `NeonDatabaseInitializer` on startup, `CREATE TABLE IF NOT EXISTS` only |
| Seeding | Idempotent `INSERT ... ON CONFLICT (id) DO NOTHING` |

Credentials live in the git-ignored `.env.local` file locally, or in the process
environment on a host. They are never written to source control or to the publish output.

## Tables

### `machines`

| Column | Type | Notes |
|---|---|---|
| `id` | text | primary key |
| `machine_code` | text | not null, unique |
| `machine_name` | text | not null |
| `department` | text | not null |
| `production_line` | text | not null |
| `machine_type` | text | not null |
| `is_active` | boolean | not null |
| `created_at` | timestamptz | not null |
| `updated_at` | timestamptz | not null |
| `planned_production_minutes` | integer | not null |
| `ideal_cycle_time_seconds` | double precision | not null |

### `shifts`

| Column | Type | Notes |
|---|---|---|
| `id` | text | primary key |
| `shift_code` | text | not null, unique |
| `shift_name` | text | not null, unique |
| `start_time` | time | not null |
| `end_time` | time | not null |
| `is_active` | boolean | not null |

### `production_records`

| Column | Type | Notes |
|---|---|---|
| `id` | text | primary key |
| `machine_id` | text | not null, FK → `machines(id)` `ON DELETE RESTRICT` |
| `production_date` | date | not null |
| `shift_id` | text | not null, FK → `shifts(id)` `ON DELETE RESTRICT` |
| `planned_production_time_minutes` | integer | not null |
| `operating_time_minutes` | integer | not null |
| `total_production_count` | integer | not null |
| `good_production_count` | integer | not null |
| `rejected_production_count` | integer | not null |
| `ideal_cycle_time_seconds` | double precision | not null |
| `recorded_at` | timestamptz | not null |
| `updated_at` | timestamptz | not null |

Indexes:

- `ix_production_records_date_shift_machine` on (`production_date`, `shift_id`, `machine_id`)
- `ix_production_records_recorded_at` on (`recorded_at` DESC)

### `downtime_records`

| Column | Type | Notes |
|---|---|---|
| `id` | text | primary key |
| `machine_id` | text | not null, FK → `machines(id)` `ON DELETE RESTRICT` |
| `shift_id` | text | not null, FK → `shifts(id)` `ON DELETE RESTRICT` |
| `production_date` | date | not null |
| `occurred_at` | timestamptz | not null |
| `start_time` | time | not null |
| `end_time` | time | not null |
| `category` | text | not null |
| `duration_minutes` | integer | not null |
| `reason` | text | nullable |
| `remarks` | text | nullable |
| `recorded_at` | timestamptz | not null |

Indexes:

- `ix_downtime_records_date_shift_machine` on (`production_date`, `shift_id`, `machine_id`)
- `ix_downtime_records_recorded_at` on (`recorded_at` DESC)

## Constraints verified

| Constraint | Verified |
|---|---|
| Primary key `id` on all four tables | Yes |
| `machines.machine_code` unique | Yes (duplicate insert rejected, SQLSTATE 23505) |
| `shifts.shift_code`, `shifts.shift_name` unique | Yes |
| `production_records.machine_id` → `machines.id` | Yes (invalid insert rejected, SQLSTATE 23503) |
| `production_records.shift_id` → `shifts.id` | Yes |
| `downtime_records.machine_id` → `machines.id` | Yes |
| `downtime_records.shift_id` → `shifts.id` | Yes |

The verification inserted a machine, a production record and an update inside a single
transaction, read the row back, attempted one foreign-key violation and one duplicate
code, and then **rolled the transaction back**. No verification row was persisted.

## Data observed

| Table | Rows at verification time |
|---|---|
| `machines` | 5 (fictional seed machines) |
| `shifts` | 3 (Shift A, B, C) |
| `production_records` | 0 |
| `downtime_records` | 0 |

Dashboard figures therefore come from the deterministic sample provider until records
are entered; once a record exists for a date/shift, that slice uses entered records only.

## Uniqueness of production slots

The "one production record per machine / date / shift" rule is enforced in the
application layer (`IProductionRecordRepository.ExistsAsync`, which excludes the edited
record's own id) and returns a friendly validation error. There is **no database-level
unique index** for this combination yet, so two concurrent submissions could theoretically
race. Adding the index is recommended before multi-user production use:

```sql
-- Proposal only. Review on a maintenance window and take a backup first.
CREATE UNIQUE INDEX CONCURRENTLY IF NOT EXISTS ux_production_records_machine_date_shift
    ON production_records (machine_id, production_date, shift_id);
```

This project does not apply schema changes automatically except the additive
`CREATE TABLE IF NOT EXISTS` / `CREATE INDEX IF NOT EXISTS` statements in
`NeonDatabaseInitializer`.

## Migration policy

- There is no EF Core migration history in this project; the additive initializer is the
  schema bootstrap.
- Never drop tables or delete existing records as part of a deployment.
- Inspect any schema change, take a Neon branch/backup, and apply it explicitly.
- Repository SQL is fully parameterized; no string-concatenated user input reaches the
  database.
