# Project architecture

## Purpose

OEE Pulse is a server-rendered ASP.NET Core MVC application for industrial Overall
Equipment Effectiveness (OEE) monitoring. It calculates Availability, Performance,
Quality and OEE from production and downtime records, and presents them through a
dashboard, analytics, reports, alerts and machine management screens.

All machine, production and downtime values used in the demonstration dataset are
fictional. The application has **no connection to PLCs, OPC UA servers, MQTT brokers,
SCADA or MES systems**, and it never presents sample data as live telemetry.

## Technology stack

| Layer | Technology |
|---|---|
| Runtime | .NET 10 (verified with SDK 10.0.404) |
| Web framework | ASP.NET Core MVC with Razor views |
| UI | Bootstrap 5, hand-written CSS in `wwwroot/css`, Chart.js for charts |
| Client scripts | Vanilla JavaScript in `wwwroot/js` |
| Authentication | Neon Managed Better Auth through a same-origin proxy |
| Database | Neon PostgreSQL, accessed with Npgsql 11 |
| Environment files | DotNetEnv 3.2 (`.env.local`, `.env`) |
| Tests | xUnit, `Microsoft.AspNetCore.Mvc.Testing` for HTTP-level tests |
| Auth bundle | npm + esbuild (`npm run build:auth`) |

## Layers

```text
Controllers/                  thin HTTP endpoints, form state, safe error responses
  ├─ DashboardController      dashboard, machine detail, dashboard CSV
  ├─ AnalyticsController      trends, comparisons, demonstration targets
  ├─ ReportsController        five report types, print view, CSV export
  ├─ AlertsController         inbox, evaluation, acknowledgement, rules
  ├─ MachinesController       master-data CRUD and activation
  ├─ ProductionController     entry, history, edit
  ├─ DowntimeController       entry and history
  ├─ AccountController        sign-in page
  ├─ NeonAuthController       allow-listed same-origin auth proxy
  └─ NeonHealthController     /health/ready

Services/                     validation, orchestration, calculations
  ├─ OeeCalculator            single source of OEE formulas (pure, no I/O)
  ├─ OeeMetricsFactory        maps records to calculator inputs
  ├─ OEEService               dashboard and machine detail view models
  ├─ OeeRangeService          date-range aggregation, sample/entered selection
  ├─ AnalyticsService         analytics view models
  ├─ LossAnalysisService      recorded vs estimated loss classification
  ├─ AlertService             rule evaluation, duplicate suppression, acknowledgement
  ├─ ReportService            five report models
  ├─ ReportCsvService         CSV writing and spreadsheet-injection protection
  ├─ MachineService           machine rules, unique code, safe delete, record counts
  ├─ ProductionEntryService   production validation, create, update
  └─ DowntimeService          downtime validation, overnight duration, overlap rejection

Repositories/                 persistence contracts and implementations
  ├─ Interfaces/              IMachineRepository, IShiftRepository,
  │                           IProductionRecordRepository, IDowntimeRecordRepository
  ├─ Implementations/*Neon*   Npgsql implementations used by the application
  └─ Implementations/*InMemory*  test/demo implementations

Data/
  ├─ Neon/NeonDatabase.cs             data source, initializer, startup failure messages
  ├─ Neon/NeonConnectionConfiguration.cs  validated DATABASE_URL settings
  └─ Seed/DemoMasterData.cs           five fictional machines and three shifts
```

Dependency direction is one-way: controllers depend on service interfaces, services
depend on repository interfaces, and repositories depend on the Npgsql data source.
`OeeCalculator` has no dependency on ASP.NET Core, configuration or the database, so
every formula is unit-testable in isolation.

## Request flow — dashboard

1. `DashboardController.Index` calls `IOEEService.GetDashboardAsync`.
2. `RepositoryBackedSampleDataProvider` asks the Neon repositories whether entered
   production records exist for the selected date and shift.
3. If records exist, the dataset is built from them only. If not, the deterministic
   sample dataset is generated. Sample and entered records are **never mixed** inside
   one date/shift slice.
4. `OeeMetricsFactory` converts records into calculator inputs, and `OeeCalculator`
   produces per-machine and weighted aggregate metrics.
5. The controller renders `Views/Dashboard/Index.cshtml`. Chart payloads are serialized
   server-side; JavaScript only draws the values it receives.

## Request flow — reports and CSV

`ReportService` builds the filtered report model once. `ReportsController.ExportCsv`
serializes that same model through `ReportCsvService`, so the download always matches
the page. Text cells are sanitized against spreadsheet formula injection and numbers
are formatted with the invariant culture. The dashboard CSV uses the same sanitizer
and the same UTF-8 BOM writer.

## Authentication and authorization

- Every MVC controller is protected by a global `AuthorizeFilter`.
- `NeonSessionAuthenticationHandler` validates the Neon Auth session cookie by calling
  the Managed Better Auth `get-session` endpoint before a request is considered
  authenticated.
- `NeonAuthController` proxies only the allow-listed routes (`get-session`,
  `sign-in/email`, `sign-up/email`, `sign-out`), strips the upstream `Domain` attribute,
  normalizes `Path=/`, and ensures `HttpOnly`, `SameSite` and (over HTTPS) `Secure`
  flags on the session cookie.
- All signed-in users currently have the same access. Role-based authorization is not
  implemented.

## Startup and configuration validation

`Program.cs` reads configuration before building the host:

1. `EnvironmentFileLoader` locates `.env.local` / `.env` from the working directory, the
   application base directory and its ancestors, so startup does not depend on the
   current directory.
2. `NeonConnectionConfiguration` validates `DATABASE_URL`: presence, URL form, host,
   placeholder host names, database, user and password. Messages never include the
   password or the complete connection string.
3. `NEON_AUTH_BASE_URL` must be an absolute http/https URL.
4. Strongly typed options (`OeeSettings`, `AlertSettings`, `DashboardSettings`) are
   bound and validated with `ValidateOnStart`, so invalid thresholds stop the app.
5. `NeonDatabaseInitializer` opens a connection, creates missing tables and indexes, and
   seeds the fictional machines and shifts with `ON CONFLICT DO NOTHING`.
6. A connection failure is re-thrown as an actionable message naming the target host,
   the configuration source and the fix.

## Failure handling

Each controller catches unexpected exceptions, logs them server-side and renders a safe
error view with a request id. Production environments use `UseExceptionHandler` and HSTS;
development uses the developer exception page. No connection string or password is
logged.

## Security headers

The middleware pipeline sets `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`,
`Referrer-Policy: no-referrer` and a restrictive `Permissions-Policy` on every response.
See `docs/KNOWN_LIMITATIONS.md` for the Content-Security-Policy follow-up.

## Health endpoint

`GET /health/ready` is anonymous and returns a small JSON document:

```json
{ "status": "ready", "postgres": "ok", "auth": "ok" }
```

It reports **application** readiness only. It is not a machine-connectivity signal and
never includes connection strings, hosts or credentials.
