# OEE Pulse — Industrial Performance Monitoring

A server-rendered **ASP.NET Core MVC** prototype for industrial **Overall Equipment Effectiveness (OEE)** monitoring, analytics, loss analysis, alerts and reporting.

The application calculates every KPI on the server from fictional production and downtime records. Machine, shift, production and downtime records use Neon PostgreSQL; sample figures remain fictional and there is no live machine connection.

> **Important:** all plants, machines, production counts, downtime events, targets and alert thresholds in this application are fictional demonstration values. This project is not connected to Hyundai or any other company's systems, machines or production data. Demonstration targets must not be presented as official company targets.

---

## Contents

- [Current scope](#current-scope)
- [Application pages](#application-pages)
- [Technology stack](#technology-stack)
- [Architecture](#architecture)
- [Data sources and persistence](#data-sources-and-persistence)
- [OEE formulas](#oee-formulas)
- [Sample dataset and verified results](#sample-dataset-and-verified-results)
- [Day 4 analytics and loss analysis](#day-4-analytics-and-loss-analysis)
- [Demonstration targets](#demonstration-targets)
- [Demonstration alerts](#demonstration-alerts)
- [Reports and CSV export](#reports-and-csv-export)
- [Validation and edge cases](#validation-and-edge-cases)
- [Getting started](#getting-started)
- [Configuration](#configuration)
- [Tests and verification](#tests-and-verification)
- [Project structure](#project-structure)
- [Known limitations](#known-limitations)
- [Future roadmap](#future-roadmap)
- [Neon integration](#neon-integration)
- [Detailed documentation](#detailed-documentation)

---

## Current scope

| Area | Status |
|---|---|
| Dashboard, OEE calculations and responsive layout | Complete |
| Fictional five-machine sample dataset | Complete |
| Machine master-data management | Complete — Neon PostgreSQL |
| Production and downtime entry with validation | Complete — Neon PostgreSQL |
| Production record editing with uniqueness and validation | Complete — Neon PostgreSQL |
| Advanced analytics, daily/weekly/monthly trends | Complete |
| Machine and shift comparisons | Complete |
| Loss analysis with recorded vs estimated indicators | Complete |
| Configurable demonstration targets | Complete — session only |
| Demonstration alert rules, evaluation and acknowledgement | Complete — session only |
| Five report types, print layout and filtered CSV export | Complete |
| Automated backend and HTTP tests | Complete — 130 passing |
| Startup configuration validation with secret-free errors | Complete |
| Baseline HTTP security headers and CSV injection protection | Complete |
| Neon PostgreSQL persistence | Connected — machines, shifts, production and downtime |
| Neon Auth | Connected — sign-up/sign-in and protected MVC pages |
| Live machine connectivity | Not included — deliberately |
| External alert notifications (email, SMS, webhooks) | Not included — deliberately |
| Durable audit trail | Not included — requires persistent storage |

This build is a **Day 4 prototype**. It does not claim live production monitoring, permanent alert history, or a durable audit trail.

## Application pages

| Route | Purpose |
|---|---|
| `/` or `/Dashboard` | Current-shift OEE dashboard, seven-day trend, shift comparison and recent alert feed |
| `/Account/Login` | Neon Auth sign-in and account creation |
| `/Dashboard/Details/{id}` | Machine-level OEE, downtime and loss detail for the selected date/shift |
| `/Machines` | Machine list, create, edit, activate/deactivate and safe delete rules |
| `/Production` | Production data entry and recent persisted records |
| `/Production/Edit/{id}` | Correct a persisted production record |
| `/Downtime` | Downtime event entry and recent persisted records |
| `/Analytics` | Date-range OEE trends, machine/shift comparisons, production analysis, targets and loss analysis |
| `/Alerts` | Alert evaluation, filters, pagination, acknowledgement and rule configuration |
| `/Alerts/Details/{id}` | Alert detail and acknowledgement |
| `/Reports` | Five filtered reports, print layout and CSV export |
| `/Home` | About this build, scope and data limitations |

The sidebar exposes the completed modules directly and keeps the prototype status visible. All pages share the same OEE calculation services.

## Technology stack

| Layer | Technology |
|---|---|
| Runtime | .NET 10 (`net10.0`) |
| Web framework | ASP.NET Core MVC |
| Views | Razor (`.cshtml`) |
| Styling | HTML5, CSS3, Bootstrap 5.3.3 plus application CSS |
| Charts | Chart.js 4.4.7, served locally |
| Icons and branding | Inline SVG sprite and local SVG assets |
| Configuration | `appsettings.json` bound through the options pattern |
| Dependency injection | Built-in ASP.NET Core DI |
| Data access | Repository interfaces with Npgsql-backed Neon PostgreSQL implementations |
| Tests | xUnit 2.9.3 with `Microsoft.NET.Test.Sdk` |
| Database | Neon PostgreSQL |
| Authentication | Neon Managed Better Auth |
| Frontend build tools | npm + esbuild for the Neon Auth browser SDK |

Bootstrap and Chart.js are vendored under `wwwroot/lib/`, so the application does not depend on a CDN at runtime.

## Architecture

```text
Browser
   │
   ▼
Controllers
   ├─ DashboardController ──► IOEEService
   ├─ AnalyticsController ──► IAnalyticsService
   ├─ AlertsController ─────► IAlertService
   ├─ ReportsController ────► IReportService + IReportCsvService
   ├─ ProductionController ─► IProductionEntryService
   ├─ DowntimeController ───► IDowntimeService
   └─ MachinesController ───► IMachineService
                                   │
                                   ▼
                         OeeCalculator / OeeMetricsFactory
                         OeeRangeService / LossAnalysisService
                         TargetComparisonBuilder / OeeTrendBuilder
                                   │
                                   ▼
                         Repository interfaces
                         Neon implementations
                         Neon PostgreSQL
                                   │
                                   ▼
                         Strongly typed view models
                                   │
                    ┌──────────────┴──────────────┐
                    ▼                             ▼
              Razor views                  JSON chart payloads
                                            Chart.js (presentation only)
```

Design decisions:

- **One calculation engine.** `OeeCalculator` owns all Availability, Performance, Quality and OEE formulas. Controllers, Razor views and JavaScript never duplicate them.
- **Weighted aggregation.** Plant, range and comparison totals are calculated from summed time and count inputs, not by averaging percentages. This avoids distorted results when assets have different planned times.
- **Range calculations are explicit.** `OeeRangeService` builds one slice per date/shift pair and uses `OeeCalculator.CalculateAggregate` for each aggregate. Daily, weekly and monthly trends are re-aggregated from those inputs.
- **Recorded and estimated losses stay distinct.** Downtime minutes come from recorded events. Performance loss and the time equivalent of rejected units are labelled as calculated estimates.
- **Target rules are shared.** Analytics and reports use `TargetComparisonBuilder`, so target achievement cannot drift between modules.
- **Data access is replaceable.** Controllers depend on service interfaces; services depend on repository interfaces. Npgsql-backed Neon repositories persist data without changing formulas or views.
- **Charts render server-supplied values.** Chart.js configures presentation only.
- **Configuration is validated at startup.** Invalid OEE thresholds, alert rules or sample settings stop the application instead of producing misleading ratings.
- **No background work.** Alert evaluation, report generation and all calculations happen during an explicit request.

### Request flow — dashboard

1. `DashboardController.Index()` calls `IOEEService.GetDashboardAsync()`.
2. The repository-backed sample provider checks whether session production records exist for the selected date and shift.
3. `OeeMetricsFactory` converts the selected record set into machine metrics through `OeeCalculator`.
4. `OEEService` aggregates metrics, rates them against the configured targets and builds KPI cards.
5. The range service builds the seven-day trend and all-shift comparison for the selected date.
6. The Razor view renders the page and serializes chart data into a JSON script block.
7. `dashboard.js` renders the OEE, production, downtime, loss and seven-day trend charts.

### Request flow — analytics and reports

1. The controller normalizes the start/end date and filter values.
2. `DateRangeRules` validates the inclusive range (maximum 366 days).
3. `OeeRangeService` loads entered records for the range and fills each date/shift pair with entered records when available, otherwise deterministic sample records.
4. `OeeCalculator.CalculateAggregate` produces each date/shift aggregate and any comparison aggregate.
5. `OeeTrendBuilder`, `LossAnalysisService` and `TargetComparisonBuilder` build the display models.
6. Reports reuse the same report model for HTML, print and CSV so exports match the screen.

## Data sources and persistence

Production and downtime entries and machine/shift master data are stored in Neon
PostgreSQL. Demo targets, alert rules, alerts and acknowledgements remain process-local.

| Source | Behaviour | Persistence |
|---|---|---|
| Deterministic sample data | Generated for any date/shift when no entered production records exist for that date/shift | Regenerated per request; effectively fixed |
| Production and downtime records | Entered through the Production and Downtime pages | Neon PostgreSQL |
| Machine master-data changes | Created/edited through the Machines pages | Neon PostgreSQL |
| Demonstration targets | Edited on the Analytics page | Lost on application restart |
| Alert rules and alerts | Edited/evaluated on the Alerts page | Lost on application restart |
| Acknowledgements | Stored on the in-memory alert record | Lost on application restart |

### Sample-versus-entered rule

For each **date and shift**:

- If at least one production record exists for that date/shift, the calculation uses **only** entered records for that slice.
- If none exist, the calculation uses the deterministic fictional sample dataset.
- Sample and entered records are **never mixed inside one date/shift calculation**.

This rule applies consistently to the dashboard, analytics, alerts, reports and machine detail pages. A range can contain a mix of entered-data and sample-backed slices; the UI labels that explicitly.

### Shift model

| Shift | Window |
|---|---|
| Shift A | 06:00 – 14:00 |
| Shift B | 14:00 – 22:00 |
| Shift C | 22:00 – 06:00 (overnight) |

Shift C crosses midnight. Its production date is the date on which the shift starts; the end date is the following day.

## OEE formulas

All values use a 0–100 percentage scale.

```text
Availability = Operating Time / Planned Production Time × 100

Performance  = (Ideal Cycle Time × Total Production Count) / Operating Time × 100

Quality      = Good Production Count / Total Production Count × 100

OEE          = Availability × Performance × Quality / 10,000
```

Where:

```text
Operating Time = Planned Production Time − Downtime
```

Time units are normalized before division. Performance converts operating minutes to seconds so it is consistent with ideal cycle time in seconds. Implied Performance above 100% is capped at 100% and flagged as a data-quality issue.

### Weighted aggregate

The plant or range result is **not** the arithmetic mean of machine OEE values. The calculator:

1. Sums planned minutes, downtime minutes, total units and good units across assets or periods.
2. Derives operating minutes from the summed planned and downtime minutes.
3. Sums each asset's theoretical production seconds (`ideal cycle time × total count`).
4. Recalculates Availability, Performance, Quality and OEE from those aggregate inputs.

### Worked example — Shift A sample

```text
Planned production time   2,330 min
Downtime                    345 min
Operating time            1,985 min
Total production           13,605 units
Good production            13,309 units
Rejected production           296 units
Theoretical production    114,250 s

Availability = 1,985 / 2,330 × 100
             = 85.1931%

Performance  = 114,250 / (1,985 × 60) × 100
             = 95.9278%

Quality      = 13,309 / 13,605 × 100
             = 97.8243%

OEE          = 85.1931 × 95.9278 × 97.8243 / 10,000
             = 79.9458%
```

With the demonstration 85% target and 70% warning floor, the sample shift is rated **Needs attention**.

## Sample dataset and verified results

The deterministic dataset contains 40 hourly production records (5 assets × 8 hours) and 20 downtime events across seven categories. Each machine's hourly counts reconcile to its shift total, and the machine totals reconcile to the weighted aggregate.

### Machine results — Shift A

| Machine | Planned min | Downtime min | Operating min | Total | Good | Rejected | Availability | Performance | Quality | OEE |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Assembly Line 01 | 480 | 38 | 442 | 3,180 | 3,102 | 78 | 92.08% | 95.93% | 97.55% | **86.17%** |
| Assembly Line 02 | 480 | 62 | 418 | 2,975 | 2,910 | 65 | 87.08% | 94.90% | 97.82% | **80.82%** |
| Welding Station 01 | 450 | 72 | 378 | 2,150 | 2,098 | 52 | 84.00% | 94.80% | 97.58% | **77.70%** |
| Painting Station 01 | 480 | 140 | 340 | 1,510 | 1,456 | 54 | 70.83% | 92.52% | 96.42% | **63.19%** |
| Inspection Station 01 | 440 | 33 | 407 | 3,790 | 3,743 | 47 | 92.50% | 100.00%* | 98.76% | **91.35%** |
| **All assets (weighted)** | **2,330** | **345** | **1,985** | **13,605** | **13,309** | **296** | **85.19%** | **95.93%** | **97.82%** | **79.95%** |

\* Inspection performance is capped at 100% because the recorded count and cycle time imply a speed above the ideal. The calculator flags this as a data-quality condition instead of displaying an impossible value.

### Downtime breakdown

| Category | Minutes | Share of downtime |
|---|---:|---:|
| Machine Breakdown | 158 | 45.8% |
| Changeover | 77 | 22.3% |
| Material Shortage | 53 | 15.4% |
| Quality Issues | 32 | 9.3% |
| Planned Maintenance | 13 | 3.8% |
| Operator Stoppage | 5 | 1.4% |
| Other Downtime | 7 | 2.0% |
| **Total** | **345** | **100%** |

The sample data is deterministic and fictional. Selecting another date or shift replays the same structured sample scenario; it is not historical production data.

## Day 4 analytics and loss analysis

### Analytics (`/Analytics`)

- Inclusive date-range filter with a default 30-day window and a maximum of 366 days.
- Optional machine and shift filters.
- Daily, weekly and monthly OEE trends with Availability, Performance and Quality series.
- Machine comparison with weighted OEE and target rating.
- Shift comparison with weighted OEE, output and machine count.
- Production analysis: total, good, rejected, rejection rate, target units, achievement and difference.
- Target-versus-actual table for OEE, Availability, Performance, Quality and production units.
- Source strip that distinguishes sample data from session-entered records.
- Empty, invalid and overlong ranges render a friendly message instead of an exception.
- All trends and comparisons are calculated server-side. Chart.js only draws the supplied arrays.

### Loss analysis

The loss module classifies losses into the three OEE categories:

| Category | Loss type | Source | Calculation |
|---|---|---|---|
| Availability | Equipment failure, setup, material shortage, planned stoppage, operator and other stoppage | **Recorded** | Sum of recorded downtime minutes by category |
| Performance | Reduced speed and minor stops | **Estimated** | `(100 − Performance%) × Operating minutes` |
| Quality | Process defects | **Recorded** | Recorded downtime caused by quality issues |
| Quality | Rejected products | **Estimated time; recorded count** | `Rejected count × average ideal cycle time` |

The page shows:

- total loss minutes and the split between recorded and estimated minutes;
- minutes, planned-time percentage and contribution percentage for each item;
- the largest category and largest single loss item;
- machine-wise availability, performance and quality loss totals;
- a methodology note stating that minor stops and rework are not separately captured.

Estimated values are labelled **Estimated**. The UI never presents a calculated estimate as a measured event.

## Demonstration targets

Targets are configurable and explicitly labelled as demonstration values. They are **not official company targets**.

| Target | Default |
|---|---:|
| OEE | 85.0% |
| Availability | 90.0% |
| Performance | 95.0% |
| Quality | 99.0% |
| Production | 2,800 units per machine-shift |

The Analytics page can update these values for the current application session. Production targets scale with the number of evaluated machine-shifts:

```text
Production target = units per machine-shift × evaluated machine-shifts
```

Updates are validated and held in memory only. Restarting the application restores the values from `OeeSettings`.

## Demonstration alerts

Alerts are generated only when a user presses **Evaluate alerts**. There is no background monitor, scheduler, email, SMS, webhook or external notification.

### What is evaluated

For the selected production date and optional shift, each machine-shift is checked against the configured rules:

| Alert | Condition | Default warning | Default critical |
|---|---|---:|---:|
| OEE below target | OEE < demonstration target | 70% | 60% |
| Availability below target | Availability < target | 85% | 75% |
| Performance below target | Performance < target | 90% | 80% |
| Quality below target | Quality < target | 97% | 95% |
| Downtime above limit | Recorded downtime ≥ limit | 60 min | 120 min |
| Rejection rate above limit | Rejected / total ≥ limit | 3% | 5% |

For higher-is-better metrics, the severity is:

- **Information** when the value is below the target but at or above the warning threshold;
- **Warning** when below the warning threshold and at or above the critical threshold;
- **Critical** when below the critical threshold.

Downtime and rejection alerts are **Warning** above the warning limit and **Critical** at or above the critical limit.

### Duplicate prevention

Before an alert is stored, the in-memory store checks for an unacknowledged alert with the same key:

```text
production date | shift | machine | alert type
```

An open duplicate is skipped and counted in the evaluation result. After an alert is acknowledged, a later evaluation can create a new alert for the same condition. Acknowledged history is kept in memory but is not a permanent audit trail.

### Filters and acknowledgement

- Filter by machine, severity, shift, date range and open/acknowledged status.
- Paginated results with totals and severity counts.
- Alert details show actual value, threshold, target basis, data source and timestamps.
- Acknowledge from the list or detail page. Duplicate acknowledgement is rejected with a friendly message.
- Acknowledgement is session-only. No user identity is recorded, and no durable audit log exists.

## Reports and CSV export

Five report types are available at `/Reports`:

| Report | Contents |
|---|---|
| Daily Production | One row per date/shift/machine with times, counts and OEE |
| Machine Performance | One row per machine with weighted metrics and top loss contributors |
| Shift Performance | One row per shift with weighted metrics and machine count |
| Downtime | Recorded downtime events with category, duration, reason and source |
| OEE Summary | Target-versus-actual metrics plus the loss-analysis breakdown |

All reports support:

- inclusive start and end dates (default 7 days, maximum 366 days);
- machine and shift filters;
- validation of reversed or overlong ranges;
- a print-friendly A4 landscape layout;
- a filtered CSV download generated from the same model as the page.

CSV details:

- UTF-8 with BOM so Excel opens non-ASCII text correctly.
- Invariant date and number formatting.
- Text cells beginning with `=`, `+`, `-`, `@`, tab, carriage return or line feed are prefixed with an apostrophe to prevent spreadsheet formula injection.
- Quoted and escaped commas, quotes and line breaks.
- Empty result sets still export headers and a clear source note rather than failing.
- Invalid filters redirect back to the report page with an error message instead of downloading a misleading file.

## Validation and edge cases

| Guard | Behaviour |
|---|---|
| Planned production time ≤ 0 | Rejected |
| Downtime < 0 or > planned time | Rejected |
| Operating time outside 0..planned time | Rejected |
| Ideal cycle time ≤ 0 | Rejected |
| Total production < 0 | Rejected |
| Good production < 0 or > total | Rejected |
| Operating time = 0 | Percentages return 0 instead of dividing by zero |
| Total production = 0 | Quality returns 0 |
| Implied Performance > 100% | Capped at 100% and flagged |
| Unknown machine ID on a record | Rejected |
| Duplicate machine IDs | Rejected |
| Shift end not after shift start | Rejected |
| Negative or zero downtime record | Rejected |
| Reversed analytics/report date range | Friendly validation message |
| Range longer than 366 days | Rejected with a message |
| Invalid alert threshold ordering | Rule update rejected with field errors |
| Duplicate open alert condition | Skipped and counted |
| Repeated acknowledgement | Rejected with a friendly message |
| CSV text beginning with a formula character | Prefixed with `'` |
| Empty report result | Headers and note still render/export |

Startup options validation also checks that:

- OEE target is greater than 0 and at most 100;
- warning OEE is at least 0 and below the target;
- component warning thresholds are below their targets;
- scrap and downtime critical limits are above their warning limits;
- alert warning/critical thresholds are ordered correctly;
- the sample shift duration matches the 8-hour dataset.

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download) — developed and verified with **10.0.404**.
- A modern browser.
- A Neon project with Postgres and Managed Better Auth enabled.
- Node.js 20.19+ and npm to bundle the Neon Auth browser SDK.

### Restore, build and run

From the project directory:

```powershell
dotnet restore
npm ci
npm run build
dotnet run --launch-profile http
```

Create an account or sign in when redirected. Then open:

```text
http://localhost:5000
```

`/Dashboard` is the explicit dashboard route; `/` redirects to it. The Neon CLI keeps
`DATABASE_URL` and `NEON_AUTH_BASE_URL` in the ignored `.env.local` file for local
development. Hosted deployments should provide those variables directly. To run without a launch profile:

```powershell
dotnet run --urls "http://localhost:5000"
```

### Seed records (optional)

1. Open **Production** and enter one or more production records for a date/shift.
2. Open **Downtime** and add recorded downtime for the same date/shift.
3. Return to the dashboard or open **Analytics** for that date/shift.

The dashboard and analytics will now use the entered records for that exact date/shift. Other date/shift pairs continue to use sample data until records are entered for them.

### Run the tests

```powershell
dotnet test tests/PerformanceMonitoring.Tests/PerformanceMonitoring.Tests.csproj
```

Expected result:

```text
Passed! - Failed: 0, Passed: 106, Skipped: 0, Total: 106
```

## Configuration

Application settings live in `appsettings.json` and are bound to strongly typed options
at startup. Neon CLI connection settings come from `.env.local` locally or the process
environment on a host:

| Variable | Use |
|---|---|
| `DATABASE_URL` | Neon PostgreSQL connection for Npgsql repositories |
| `NEON_AUTH_BASE_URL` | Managed Better Auth API used by the same-origin proxy and session checks |

The app loads `.env.local` without overriding already-set process variables. Keep the
environment file out of source control. Add the exact production HTTPS app origin to
the production branch's Neon Auth trusted domains before enabling production sign-in.

### Dashboard settings

| Key | Purpose | Sample value |
|---|---|---|
| `DashboardSettings:PlantName` | Plant display name | `Demo Plant 01` |
| `DashboardSettings:PlantSubtitle` | Facility description | `Fictional automotive facility` |
| `DashboardSettings:ShiftName` | Default sample shift label | `Shift A` |
| `DashboardSettings:ShiftStartHour` | Default shift start hour (0–23) | `6` |
| `DashboardSettings:ShiftDurationHours` | Shift length (1–24) | `8` |
| `DashboardSettings:DataSourceLabel` | Data-origin label | `Neon PostgreSQL with fictional sample data` |
| `DashboardSettings:IsSampleData` | Shows sample-data badge | `true` |

The built-in sample provider is defined for an 8-hour shift. Changing the duration requires replacing or extending the sample batches; the provider fails clearly rather than silently producing inconsistent data.

### OEE settings

| Key | Purpose | Sample value |
|---|---|---|
| `OeeSettings:TargetOeePercent` | Demonstration OEE target | `85.0` |
| `OeeSettings:WarningOeePercent` | OEE warning floor | `70.0` |
| `OeeSettings:AvailabilityTargetPercent` | Availability target | `90.0` |
| `OeeSettings:AvailabilityWarningPercent` | Availability warning floor | `85.0` |
| `OeeSettings:PerformanceTargetPercent` | Performance target | `95.0` |
| `OeeSettings:PerformanceWarningPercent` | Performance warning floor | `90.0` |
| `OeeSettings:QualityTargetPercent` | Quality target | `99.0` |
| `OeeSettings:QualityWarningPercent` | Quality warning floor | `97.0` |
| `OeeSettings:ScrapWarningPercent` | Scrap warning limit | `2.0` |
| `OeeSettings:ScrapCriticalPercent` | Scrap critical limit | `5.0` |
| `OeeSettings:DowntimeWarningPercent` | Downtime warning limit | `10.0` |
| `OeeSettings:DowntimeCriticalPercent` | Downtime critical limit | `15.0` |
| `OeeSettings:ProductionTargetUnitsPerMachineShift` | Demonstration production target | `2800` |

### Alert settings

| Key | Purpose | Sample value |
|---|---|---|
| `AlertSettings:AlertsEnabled` | Enables explicit alert evaluation | `true` |
| `AlertSettings:OeeWarningPercent` / `OeeCriticalPercent` | OEE alert thresholds | `70.0` / `60.0` |
| `AlertSettings:AvailabilityWarningPercent` / `AvailabilityCriticalPercent` | Availability alert thresholds | `85.0` / `75.0` |
| `AlertSettings:PerformanceWarningPercent` / `PerformanceCriticalPercent` | Performance alert thresholds | `90.0` / `80.0` |
| `AlertSettings:QualityWarningPercent` / `QualityCriticalPercent` | Quality alert thresholds | `97.0` / `95.0` |
| `AlertSettings:DowntimeWarningMinutes` / `DowntimeCriticalMinutes` | Downtime alert limits | `60` / `120` |
| `AlertSettings:RejectionWarningPercent` / `RejectionCriticalPercent` | Rejection alert limits | `3.0` / `5.0` |

Alert rules can also be edited for the current session on the Alerts page. Configuration values remain the restart baseline.

## Tests and verification

### Automated tests — 130 passing

The test project at `tests/PerformanceMonitoring.Tests/` covers:

- exact OEE calculation, zero-time handling and performance capping;
- invalid inputs and weighted aggregation;
- sample-dashboard reconciliation, ratings and hourly totals;
- overnight Shift C handling;
- machine master-data validation and safe deletion;
- production and downtime entry validation;
- repository-backed sample/entered selection;
- date-range filtering and sample/entered separation;
- daily, weekly and monthly trend bucket reconciliation;
- analytics machine comparisons, shift comparisons and production targets;
- target-achievement rules and editable demonstration targets;
- loss classification, largest contributors and recorded/estimated flags;
- invalid and overlong analytics/report ranges;
- alert creation, severity thresholds and duplicate suppression;
- alert acknowledgement, recreation after acknowledgement and filters;
- disabled alert evaluation and rule validation;
- all five report types and filtered report data;
- filtered CSV contents, invariant formatting and UTF-8 BOM;
- CSV formula-injection protection;
- empty report/CSV results;
- production record editing, slot uniqueness across other records and invalid-edit rejection;
- machine record counts used by the management list;
- HTTP-level rendering of the authenticated pages, anonymous redirects to sign-in,
  health output without connection details, and CSV downloads.

The HTTP-level tests start the real application pipeline with a test-only authentication
handler, so they read the configured Neon database and require `DATABASE_URL` and
`NEON_AUTH_BASE_URL` to be available (as for a normal `dotnet run`).

Run them with the command in [Getting started](#getting-started).

### Application verification

| Check | Result |
|---|---|
| `dotnet clean` | Completed |
| `dotnet restore` | Succeeded |
| `dotnet build` | 0 warnings, 0 errors |
| `dotnet test tests/PerformanceMonitoring.Tests/PerformanceMonitoring.Tests.csproj` | 130 passed, 0 failed |
| `dotnet build -c Release` | 0 warnings, 0 errors |
| `dotnet publish -c Release -o ./publish` | Succeeded, static assets present, no credentials |
| Route protection and health (published app) | Protected routes redirect; login and `/health/ready` return 200 |

Authenticated pages are verified at the HTTP level by the integration tests. Interactive
browser QA (JavaScript charts, responsive layout, click-through flows) was **not** re-run
in this finalization pass; see `docs/TESTING_REPORT.md` for the exact gaps.

## Project structure

```text
PerformanceMonitioring/                 ← workspace folder as provided
├─ Configuration/
│  ├─ AlertSettings.cs
│  ├─ DashboardSettings.cs
│  └─ OeeSettings.cs
├─ Controllers/
│  ├─ AlertsController.cs
│  ├─ AnalyticsController.cs
│  ├─ DashboardController.cs
│  ├─ DowntimeController.cs
│  ├─ HomeController.cs
│  ├─ MachinesController.cs
│  ├─ ProductionController.cs
│  └─ ReportsController.cs
├─ Data/
│  ├─ InMemory/DemoProductionDataStore.cs
│  └─ Seed/DemoMasterData.cs
├─ Models/
│  ├─ AlertViewModels.cs
│  ├─ AnalyticsViewModels.cs
│  ├─ DashboardViewModel.cs
│  ├─ DowntimeRecord.cs
│  ├─ Machine.cs
│  ├─ OeeMetrics.cs
│  ├─ ProductionRecord.cs
│  ├─ ReportViewModels.cs
│  └─ ... management and entry view models
├─ Repositories/
│  ├─ Interfaces/
│  └─ Implementations/InMemory...
├─ Services/
│  ├─ AlertService.cs
│  ├─ AnalyticsService.cs
│  ├─ DateRangeRules.cs
│  ├─ DemoAlertRuleStore.cs
│  ├─ DemoTargetStore.cs
│  ├─ InMemoryAlertStore.cs
│  ├─ LossAnalysisService.cs
│  ├─ OeeCalculator.cs
│  ├─ OeeMetricsFactory.cs
│  ├─ OeeRangeService.cs
│  ├─ OeeTrendBuilder.cs
│  ├─ OEEService.cs
│  ├─ ReportCsvService.cs
│  ├─ ReportService.cs
│  ├─ TargetComparisonBuilder.cs
│  └─ ... entry and master-data services
├─ Views/
│  ├─ Alerts/{Index,Details}.cshtml
│  ├─ Analytics/Index.cshtml
│  ├─ Dashboard/{Index,Details,_KpiCard}.cshtml
│  ├─ Reports/Index.cshtml
│  ├─ Machines/...
│  ├─ Production/...
│  ├─ Downtime/...
│  └─ Shared/...
├─ wwwroot/
│  ├─ css/{site.css,dashboard.css,management.css,day4.css}
│  ├─ js/{site.js,dashboard.js,management.js,analytics.js,reports.js}
│  ├─ images/
│  └─ lib/{bootstrap,chart.js,...}
├─ tests/PerformanceMonitoring.Tests/
│  ├─ Day4AlertTests.cs
│  ├─ Day4AnalyticsTests.cs
│  ├─ Day4ReportTests.cs
│  ├─ Day4TestFactory.cs
│  ├─ OeeCalculatorTests.cs
│  ├─ OEEServiceTests.cs
│  └─ ... Day 2/3 service tests
├─ docs/dashboard-preview.png
├─ Properties/launchSettings.json
├─ appsettings.json
├─ Program.cs
├─ PerformanceMonitoring.csproj
└─ README.md
```

> The workspace folder is named `PerformanceMonitioring` (with an extra “i”, as provided). The project file and C# namespace use the correct spelling, `PerformanceMonitoring`.

## Known limitations

- **Some demonstration state remains in memory.** Targets, alert rules, alerts and acknowledgements are lost on restart; machine, production and downtime records are durable in Neon PostgreSQL.
- **No permanent audit trail.** Acknowledgement timestamps are stored only on the in-memory alert. There is no retention policy or tamper-evident log.
- **No live machine connectivity.** No OPC UA, MQTT, PLC, SCADA or MES integration exists. Sample data is never presented as live telemetry.
- **No role-based authorization.** Neon Auth protects MVC pages, but all signed-in users currently share the same access.
- **No database-level unique index on production slots.** The one-record-per-machine/date/shift rule is enforced in the application layer only; see `docs/DATABASE_SCHEMA.md` for the proposed index.
- **No Content-Security-Policy.** The baseline headers (`nosniff`, `X-Frame-Options`, `Referrer-Policy`, `Permissions-Policy`) are applied, but a nonce-based CSP is still pending because the chart pages embed inline JSON.
- **Forwarded headers are configured for Azure App Service.** `UseForwardedHeaders` trusts `X-Forwarded-For`/`X-Forwarded-Proto` with cleared known networks, matching App Service's variable front-end IPs; revisit for other proxies.
- **Not deployed.** No hosting platform has been confirmed, so no deployment has been performed.
- **No external notifications.** Alerts do not send email, SMS or webhooks. Evaluation is an explicit user action.
- **No scheduler or background monitoring.** Dates are not evaluated automatically.
- **Sample data is deterministic.** It is suitable for demonstration, not historical analysis.
- **Chart accessibility is partial.** Canvases include descriptive labels and textual tables are available for key metrics, but a complete data-table fallback for every chart is future work.
- **UI verification is browser-based.** Backend behaviour is covered by automated tests; there is no committed visual-regression suite.
- **Targets and thresholds are demonstration values.** They are configurable examples, not approved company standards.

## Future roadmap

### Phase 2 — Data foundation

- Persist demonstration targets, alert rules and alerts.
- Add role-based permissions and a durable audit trail.
- Add retention policies and production-grade database migrations.

### Phase 3 — Monitoring modules

- Scheduled alert evaluation and notification channels.
- More report formats (PDF, Excel) and scheduled delivery.
- Pareto analysis and loss waterfall drill-downs.
- Reason-code taxonomy and repeat-failure detection.
- Editable shift and reason-code configuration.

### Phase 4 — Integration and scale

- Real-time ingestion through an approved industrial data layer (for example OPC UA/MQTT via a gateway).
- SignalR or server-sent updates for near-real-time dashboards.
- Historical aggregation jobs and materialized summaries.
- Localization, time-zone handling and multi-plant tenancy.
- Automated accessibility audits, visual regression tests and load testing.

## Neon integration

The Neon CLI configures the `production` branch with PostgreSQL and Managed Better Auth.
`DATABASE_URL` connects the Npgsql repositories; the app creates its four operational
tables and indexes on startup and seeds fictional machine/shift master data. `NEON_AUTH_BASE_URL`
backs the same-origin Auth proxy; the app validates the Managed Better Auth session
before serving MVC pages. The local sign-in page uses Neon's `@neon/neon-js` SDK.

Local setup uses the ignored `.env.local` pulled by the CLI. Configure the production
app's exact HTTPS origin in Neon Auth's trusted domains before allowing users to sign
in there. All authenticated users currently have equal access. Demo targets and
alert-related state are still in memory, and sample fallback data remains fictional.

Startup validates `DATABASE_URL` before connecting (presence, URL form, host,
placeholder host names, database, user and password) and stops with an actionable,
secret-free message. Process environment variables take precedence over
`.env.local`, and a connection failure is reported with the target host and the
configuration source rather than a bare DNS error.

## Detailed documentation

| Document | Contents |
|---|---|
| [`docs/PROJECT_ARCHITECTURE.md`](docs/PROJECT_ARCHITECTURE.md) | Layers, request flows, DI, auth flow, startup validation, security headers |
| [`docs/DATABASE_SCHEMA.md`](docs/DATABASE_SCHEMA.md) | Verified tables, columns, keys, indexes, constraints and the proposed slot index |
| [`docs/OEE_FORMULAS.md`](docs/OEE_FORMULAS.md) | Formulas, units, aggregation, edge cases, performance-cap behaviour |
| [`docs/USER_GUIDE.md`](docs/USER_GUIDE.md) | Screen-by-screen usage and data-source meanings |
| [`docs/INSTALLATION_AND_SETUP.md`](docs/INSTALLATION_AND_SETUP.md) | Prerequisites, environment variables, run, tests, troubleshooting |
| [`docs/DEPLOYMENT_GUIDE.md`](docs/DEPLOYMENT_GUIDE.md) | Publish output, required server configuration, Azure/IIS/other notes |
| [`docs/TESTING_REPORT.md`](docs/TESTING_REPORT.md) | Actual commands, results, database verification and unverified gaps |
| [`docs/KNOWN_LIMITATIONS.md`](docs/KNOWN_LIMITATIONS.md) | Scope, security, database and UI limitations |
