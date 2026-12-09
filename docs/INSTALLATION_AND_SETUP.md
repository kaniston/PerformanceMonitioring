# Installation and setup

## Prerequisites

| Requirement | Version |
|---|---|
| .NET SDK | 10.0.404 (any .NET 10 SDK) |
| Node.js / npm | Node 20.19+ and npm, for the Neon Auth browser bundle |
| Neon project | PostgreSQL plus Managed Better Auth enabled |
| Neon CLI (optional) | Writes `DATABASE_URL` and related values into `.env.local` |

## 1. Restore dependencies

```bash
dotnet restore
npm ci
```

`npm ci` restores the packages used to bundle the Neon Auth SDK into
`wwwroot/js/neon-auth.bundle.js`.

## 2. Build the browser auth bundle

```bash
npm run build:auth
```

The bundle is committed, so this step is only needed after changing
`wwwroot/js/neon-auth-entry.js` or upgrading the Neon SDK.

## 3. Configure the environment

Create the git-ignored `.env.local` file in the project root (or export the same
variables in the host environment). The Neon CLI writes it for you:

```bash
neon link
neon env pull
```

Required variables:

| Variable | Purpose |
|---|---|
| `DATABASE_URL` | Neon pooled PostgreSQL URL used by the Npgsql repositories |
| `NEON_AUTH_BASE_URL` | Managed Better Auth base URL used by the auth proxy and session check |

Optional variables written by the CLI include `DATABASE_URL_UNPOOLED`, `NEON_BRANCH`,
`NEON_BRANCH_ID`, `NEON_AUTH_JWKS_URL` and `NEON_FUNCTION_HOST_SUFFIX`; the application
does not read them.

Notes:

- Values may be quoted in `.env.local`; DotNetEnv strips the quotes.
- Process environment variables take precedence over `.env.local`. Remove any stale
  exported `DATABASE_URL` if the app appears to use the wrong database.
- The application searches for `.env.local` / `.env` in the working directory, the
  application base directory and its ancestors, so `dotnet run` works from any folder.
- Startup validates the connection URL and stops with a clear message when the host is
  missing, malformed, a placeholder, or the database/user/password is absent.

## 4. Run the application

```bash
dotnet run --launch-profile http
```

Then open `http://localhost:5000` and sign in. Without a launch profile:

```bash
dotnet run --urls "http://localhost:5000"
```

On startup the application creates any missing tables and indexes and seeds the five
fictional machines and three shifts. Existing rows are never modified or deleted.

## 5. Seed demonstration records (optional)

1. Open **Production** and add a record for a machine, date and shift.
2. Open **Downtime** and add a stoppage for the same date and shift.
3. Return to the dashboard or open **Analytics**. That date/shift now uses entered records;
   other date/shift pairs continue to use sample data.

## 6. Run the tests

```bash
dotnet test tests/PerformanceMonitoring.Tests/PerformanceMonitoring.Tests.csproj
```

Expected result: `Passed! - Failed: 0, Passed: 130, Skipped: 0, Total: 130`.

The HTTP-level tests start the real application pipeline through
`WebApplicationFactory` and therefore read the configured Neon database. They do not
write records, and they replace authentication with a test-only handler.

## Configuration reference

Application settings live in `appsettings.json`; see the tables in the main
`README.md` for dashboard, OEE and alert settings. Key facts:

- `DashboardSettings:PlantName`, `ShiftStartHour` and `ShiftDurationHours` define the
  displayed plant and shift window.
- `OeeSettings` holds the demonstration targets and warning thresholds.
- `AlertSettings` holds the demonstration alert thresholds.
- Invalid thresholds stop the application at startup through `ValidateOnStart`.

## Troubleshooting

| Symptom | Cause and fix |
|---|---|
| `DATABASE_URL is not set` | No `.env.local` was found and the variable is not exported. Run `neon env pull` or set it manually. |
| `DATABASE_URL still contains a placeholder host name` | The URL is still an example. Copy the real pooled URL from the Neon console. |
| `The host name does not resolve` | The endpoint is paused/deleted, or a stale `DATABASE_URL` is exported in your shell/IDE. Remove the stale value and re-run `neon env pull`. |
| `NEON_AUTH_BASE_URL is not set` | Add the branch's auth URL to `.env.local`. |
| Sign-in redirects in a loop | The app origin must be a trusted domain in Neon Auth; localhost is preconfigured, production origins are not. |
| Pages render without styles or charts | Run `npm run build:auth` and confirm `wwwroot/lib` assets were published. |
