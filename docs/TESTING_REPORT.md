# Testing report

Date of run: 9 December 2026. Environment: Windows, .NET SDK 10.0.404, PostgreSQL 18.7 on
Neon.

## Summary

| Check | Command | Result |
|---|---|---|
| Clean | `dotnet clean` | Succeeded |
| Restore | `dotnet restore` | Succeeded |
| Debug build | `dotnet build` | Succeeded, 0 warnings, 0 errors |
| Unit and integration tests | `dotnet test tests/PerformanceMonitoring.Tests/PerformanceMonitoring.Tests.csproj` | **130 passed, 0 failed, 0 skipped** |
| Release build | `dotnet build -c Release` | Succeeded, 0 warnings, 0 errors |
| Publish | `dotnet publish -c Release -o ./publish` | Succeeded |
| Schema/constraint verification | read-only catalog queries + rolled-back transaction | Passed |
| Published app startup | `publish/PerformanceMonitoring.exe` | Started, database initializer succeeded |
| Route protection | `curl` against the published app | All protected routes redirect; login and health return 200 |

Note: bare `dotnet test` at the repository root discovers no tests because there is no
solution file and the root project is the web application. Use the test project path
above (also documented in the README).

## Test coverage

### Calculation and business rules

- Availability, performance, quality and OEE from valid inputs.
- Explicit operating-time overload and downtime-based overload consistency.
- Zero planned time, zero operating time, zero output, negative values and
  good-greater-than-total rejection.
- Performance above 100% capping and `WasPerformanceCapped` propagation.
- Weighted aggregate metrics versus naive percentage averaging.
- Duration handling for equal times and overnight ranges.
- Producing targets, achievement percentage and production-target scaling.

### Persistence and editing

- Production record creation, duplicate slot rejection, invalid quantity rejection,
  future-date rejection and operating-time-above-planned rejection.
- Production record retrieval and update, including keeping the original `RecordedAt`.
- Edit allows the record to keep its own slot and rejects a slot owned by another record.
- Invalid edits leave the stored record unchanged.
- Machine record counts for the management list.
- Machine creation with unique code, case-insensitive duplicate rejection, activation
  toggle and protected deletion.

### Reporting, alerts and CSV

- All five report types, machine/shift filters, empty results and invalid ranges.
- Alert creation, severity thresholds, duplicate suppression, acknowledgement and
  recreation after acknowledgement; disabled evaluation.
- CSV content, invariant formatting, UTF-8 BOM, empty exports and spreadsheet
  formula-injection protection.

### HTTP-level integration (new in this phase)

Seven protected routes are requested anonymously and must redirect to `/Account/Login`.
Seven authenticated routes are rendered through the real MVC pipeline with a test-only
authentication handler and must return HTML containing the page marker. The health
endpoint must return `postgres":"ok` without exposing connection details. Both CSV exports
must return `text/csv` with a UTF-8 BOM. These tests read the configured Neon database;
they do not write records.

## Database verification

Performed with catalog queries and one transaction that was always rolled back:

| Check | Result |
|---|---|
| Connection | OK (PostgreSQL 18.7) |
| Tables present | `machines`, `shifts`, `production_records`, `downtime_records` |
| Primary keys | `id` on all four tables |
| Unique constraints | `machines.machine_code`, `shifts.shift_code`, `shifts.shift_name` |
| Foreign keys | 4 correct relationships, both record tables to machines and shifts |
| Insert machine / production record | Succeeded |
| Update production record | Succeeded |
| Read back updated values | `total:1000, good:960, rejected:40` |
| Foreign-key violation rejected | Yes (SQLSTATE 23503) |
| Duplicate machine code rejected | Yes (SQLSTATE 23505) |
| Rollback | No verification rows left behind (checked by id prefix) |
| Existing data | 5 machines, 3 shifts, 0 production records, 0 downtime records |

## Application startup and failure paths

| Scenario | Observed behaviour |
|---|---|
| Normal start | Connects, initializes schema, logs host/port/database only, listens on port |
| `/health/ready` | 200 `{"status":"ready","postgres":"ok","auth":"ok"}` |
| Missing `DATABASE_URL` | Actionable message naming the variable and how to obtain it |
| Placeholder host (`@host/...`) | Rejected during configuration validation, before any connection attempt |
| Unresolvable host | Startup error names the target and configuration source and explains the DNS failure; password never printed |
| Security headers | `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy` present |

## Publish verification

- `publish/` contains the application, dependencies, `web.config` and `wwwroot`.
- `wwwroot/js/dashboard.js`, `wwwroot/css/dashboard.css`,
  `wwwroot/lib/chart.js/chart.umd.min.js` and `wwwroot/js/neon-auth.bundle.js` are present.
- No `.env.local` and no `postgres://` / `postgresql://` / `npg_` strings in the output.

## Not verified (honest gaps)

- **No interactive browser session.** The authenticated checks are HTTP-level renderings
  through the test host. Chart canvases, JavaScript console errors, responsive layout and
  click-through behaviour were not inspected in a browser during this phase.
- **No committed live-database write test.** Writing to the shared Neon database and
  restarting to observe persistence would create records in a database that may hold
  valuable data. The write path was verified inside a rolled-back transaction instead.
  Run the post-deployment checklist in `docs/DEPLOYMENT_GUIDE.md` against a dedicated
  environment to confirm restart persistence.
- **No CI pipeline.** Commands are run locally.
- **No load, penetration or accessibility audit.**
