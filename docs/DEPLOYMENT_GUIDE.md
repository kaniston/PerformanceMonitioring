# Deployment guide

> **Hosting platform selected by the user: Azure App Service (Linux, .NET 10).**
> The application is prepared and published locally; nothing has been deployed yet.
> Do not treat this document as a completed deployment.

## Status

| Step | Status |
|---|---|
| Hosting platform | **Azure App Service (Linux, .NET 10)** — user selected |
| Release build | Succeeded, 0 warnings, 0 errors |
| Publish output | Generated in `publish/` (git-ignored) |
| Static assets in publish output | Verified present |
| Forwarded headers (Azure TLS termination) | **Enabled in code** |
| Production logging overrides | `appsettings.Production.json` added |
| Credentials in publish output | None found |
| Credentials in Git history | None found |
| Deployed | **Not deployed** (awaiting user approval) |

## Azure readiness changes made in code

- `Program.cs` now calls `UseForwardedHeaders(XForwardedFor | XForwardedProto)` with cleared
  known networks/proxies, so the app sees the public HTTPS scheme/host behind App Service's
  TLS termination. This keeps HSTS, HTTPS redirection and the `Secure` cookie behaviour correct.
- `appsettings.Production.json` lowers framework/Npgsql noise to `Warning` in production.
- `PerformanceMonitoring.csproj` excludes `package.json`/`package-lock.json` from publish output.

## Required Azure resources

Create these in one resource group (e.g. `rg-oee-demo`):

1. **Resource group** — `rg-oee-demo` (region: pick one close to the Neon region, e.g. Southeast Asia if Neon is `ap-southeast-1`).
2. **App Service plan** — Linux, .NET 10 runtime. See pricing section.
3. **Web App** — Linux, runtime stack `.NET 10 (LTS)` (or `.NET 10`), OS Linux.
4. **(Optional) Application Insights** — for request/exception telemetry. Not required for the demo;
   the app already logs to stdout which App Service captures.

No Azure database is needed: the app uses the existing **Neon PostgreSQL** project and its
Managed Auth service. Do not recreate or replace the database.

## Subscription, pricing and hosting requirements

- **Subscription**: any Azure subscription. A free trial gives USD 200 credit for 30 days;
  an Azure for Students subscription gives free credits without a credit card. Either is
  enough for this demo.
- **App Service plan tiers**:
  - **F1 (Free)** — 1 GB RAM, 60 CPU minutes/day, **no Always On**, app sleeps after ~20 min
    idle, cold start on first request. Acceptable for a short demo, but the health check and
    first page load will be slow after idle.
  - **B1 (Basic)** — ~USD 13/month, 1.75 GB RAM, Always On available, custom domains + SNI
    SSL. Recommended for a reliable internship demo.
  - **S1 (Standard)** — ~USD 70/month, adds slots, backups, autoscale. Not needed for a demo.
- **Neon**: keep the existing free-tier project; no paid Neon resources needed. Confirm the
  branch is not paused (Neon free tier pauses after inactivity; wake it before the demo).
- **Outbound networking**: App Service must reach the Neon host on TCP 5432 (PostgreSQL) and
  the Neon Auth base URL over HTTPS 443. These are allowed by default; no VNet/NSG changes
  needed unless you add private endpoints.
- **TLS**: App Service provides a free `*.azurewebsites.net` certificate; "HTTPS Only" is
  enforced at the platform. No custom certificate needed for the demo.
- **.NET 10 availability**: confirm the runtime stack `.NET 10` is offered in the chosen
  region before creating the plan; if not, use a container image or pick another region.

## Required application settings (Azure App Settings)

Set these in the Web App → Configuration → Application settings (they become environment
variables; values are stored encrypted by Azure and never appear in the publish folder or repo):

| Name | Value | Notes |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Production` | Activates HSTS, exception handler, Production logging |
| `DATABASE_URL` | `postgresql://<user>:<password>@<endpoint>-pooler.<region>.aws.neon.tech/<db>` | The **pooled** connection URL from the Neon console. Copy it exactly; do not wrap in quotes. |
| `NEON_AUTH_BASE_URL` | `https://<endpoint>.neonauth.<region>.aws.neon.tech/<db>/auth` | Same branch as `DATABASE_URL`. |
| `WEBSITE_RUN_FROM_PACKAGE` | `1` | (Recommended) runs the app directly from the zip, faster cold starts and atomic swaps. |

### Configuring the Neon connection string securely

1. In the Neon console, open the project → branch → **Connection string**, choose **Pooled connection**,
   and copy the `postgresql://...` URL (it contains the password — treat it as a secret).
2. In Azure Portal → Web App → **Configuration** → **Application settings** → **New application setting**.
3. Name: `DATABASE_URL`, Value: paste the URL. Click OK. Do **not** put it in `appsettings.json`,
   `web.config`, source code, or commit it.
4. Repeat for `NEON_AUTH_BASE_URL`.
5. Set `ASPNETCORE_ENVIRONMENT` = `Production`.
6. Click **Save** (this restarts the app).
7. Verify the app started: **Log stream** should show `Neon PostgreSQL target ... (password set)`
   and `Now listening on`. It must NOT show the password or full URL.

The app validates `DATABASE_URL` on startup and fails fast with an actionable, secret-free message
if it is missing, malformed, a placeholder, or unresolvable. Azure surfaces that as a startup
failure in the log stream.

### Neon Auth trusted domain

Before sign-in works on the Azure hostname, add the exact origin to the production branch's
Neon Auth trusted domains:

- `https://<your-app-name>.azurewebsites.net`

Then set `NEON_AUTH_BASE_URL` to that same branch and confirm the session cookie is issued with
`HttpOnly`, `SameSite=Lax` and `Secure` (the forwarded-headers change ensures `Secure` is set on
HTTPS requests).

## Step-by-step Azure deployment

### 0. Prerequisites

- Azure CLI installed (`az --version`) or use the Azure Portal.
- An Azure subscription with permission to create resources.
- `dotnet` 10 SDK installed locally (`dotnet --version` → 10.x).
- The repository built and published (steps below).

### 1. Build and publish locally (no secrets)

```bash
cd <project-root>
dotnet clean
dotnet restore
dotnet build -c Release
dotnet publish -c Release -o ./publish
```

`publish/` is git-ignored. Confirm no `.env`/`.env.local` and no connection URLs exist in it
(see the verification section). Do not zip or upload `.env.local`.

### 2. Create the Azure resources

Portal (or CLI):

```bash
az group create --name rg-oee-demo --location southeastasia
az appservice plan create --name plan-oee-demo --resource-group rg-oee-demo \
  --is-linux --sku B1
az webapp create --name <unique-app-name> --resource-group rg-oee-demo \
  --plan plan-oee-demo --runtime "DOTNET|10.0"
```

Pick a globally unique `<unique-app-name>`; the default URL becomes
`https://<unique-app-name>.azurewebsites.net`.

### 3. Configure application settings

Portal → Web App → Configuration → Application settings → add the four settings in the table
above (`ASPNETCORE_ENVIRONMENT`, `DATABASE_URL`, `NEON_AUTH_BASE_URL`, `WEBSITE_RUN_FROM_PACKAGE`).
Save (restarts the app).

### 4. Configure health check

Portal → Web App → Health check → enable → path `/health/ready` → Save.
Azure will mark the instance unhealthy and restart it if `/health/ready` stops returning 200.

### 5. Enable HTTPS only

Portal → Web App → TLS/SSL settings → HTTPS Only → On.

### 6. Deploy the publish folder as a zip

```bash
cd publish
zip -r ../app.zip .
cd ..
az webapp deploy --resource-group rg-oee-demo --name <unique-app-name> \
  --src-path app.zip --type zip
```

Or use the Portal: Web App → Deployment Center → ZIP deploy, upload `app.zip`.

Do **not** upload `.env.local` or any file containing `DATABASE_URL`.

### 7. (Optional) Always On

Portal → Web App → Configuration → General settings → Always On → On (requires B1 or higher).
Recommended so the app does not sleep between demo sessions.

### 8. Set the startup command (only if needed)

The default startup command (`dotnet PerformanceMonitoring.dll`) works for the generated
publish output. Only override it if you change the entry assembly name.

## Post-deployment verification (required before claiming success)

1. `GET https://<app>.azurewebsites.net/health/ready` → 200 `{"status":"ready","postgres":"ok","auth":"ok"}`.
2. `https://<app>.azurewebsites.net/Account/Login` loads and sign-in succeeds for an
   allowed origin (Neon Auth trusted domain configured).
3. `/Dashboard` renders KPI values and charts.
4. Create one production record and one downtime record; restart the app (Portal → Restart)
   and confirm both are still listed — data must survive a restart.
5. Download a report CSV and open it in Excel.
6. Confirm no connection string, password or stack trace appears in responses or logs
   (Log stream / Application Insights).
7. Confirm `DATABASE_URL` and `NEON_AUTH_BASE_URL` exist only in Azure App Settings, never
   in the repository or publish folder.

## Secret verification commands (run before every deploy)

```bash
# Git: no tracked env files or connection URLs
git ls-files | grep -E '\.env' || echo "no tracked env files"
git grep -n "postgres://" -- . || echo "no tracked connection URLs"

# Publish folder: no env files, no connection URLs, no host names
find publish -iname '*.env*' -o -iname '*.local' | grep . && echo "FOUND ENV FILES" || echo "clean"
grep -rl "postgres://" publish || echo "no connection URLs in publish"
grep -rl "neon.tech" publish || echo "no neon hosts in publish"
```

All four should print the "clean"/"no …" lines.

## Rollback

Redeploy the previous `app.zip` (keep a copy of each successful artifact). The application
only runs additive `CREATE TABLE IF NOT EXISTS` / `CREATE INDEX IF NOT EXISTS` statements on
startup, so a rollback does not need to reverse schema changes, and it never deletes data.
On Azure, use Deployment Center → previous deployment, or re-run `az webapp deploy` with the
older zip.

## Known limitations relevant to Azure

- No Content-Security-Policy (tracked in `docs/KNOWN_LIMITATIONS.md`).
- Alert rules, targets and generated alerts are in-memory and reset on app restart/redeploy.
- No CI/CD pipeline is configured; deploys are manual zip deploys.
- Neon free tier may pause the database after inactivity; wake it before the demo.
- F1 free tier sleeps the app; use B1 + Always On for a reliable demo.
