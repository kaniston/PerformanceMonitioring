# Data access status

## Provider selection

No database engine has been selected or approved for this project. The project therefore
does **not** install SQL Server, PostgreSQL, MySQL, SQLite or Entity Framework Core
packages, and no connection string or migration is invented.

## Current implementation

`InMemory/DemoProductionDataStore.cs` is a process-local demonstration store. It is
registered as a singleton and is accessible only through repository interfaces:

- `IMachineRepository`
- `IProductionRecordRepository`
- `IDowntimeRecordRepository`
- `IShiftRepository`

The store is seeded with the five fictional machines and three demonstration shifts.
Production and downtime records entered through the UI are kept only for the lifetime of
the process. They are clearly labelled as demonstration data and are not persisted.

The existing deterministic `SampleDataProvider` remains the fallback for a selected
date/shift that has no entered production records. This prevents sample and entered
records from being silently mixed in one OEE calculation. When at least one entered
production record exists for the selected date and shift, the repository-backed provider
uses only the entered records for that date and shift.

## Adding a confirmed provider later

1. Get the database platform approved.
2. Add the provider package (for example, `Microsoft.EntityFrameworkCore.SqlServer`).
3. Implement the repository interfaces against the selected provider or an ORM.
4. Replace the in-memory repository registrations in `Program.cs`.
5. Add migrations and seed scripts using the confirmed schema.
6. Supply the connection string through environment variables or user secrets:
   `ConnectionStrings__ProductionDatabase=...`.
7. Remove the demonstration labels only after the data is real and governed.
