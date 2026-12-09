# Known limitations

Everything below reflects the implementation as of 9 December 2026. Nothing here is
planned to be hidden from a demonstration audience.

## Data and monitoring scope

- **No live machine connectivity.** There is no PLC, OPC UA, MQTT, SCADA or MES
  integration. Sample data is deterministic and fictional and is never presented as live
  telemetry.
- **Application health is not machine health.** `/health/ready` reports database and auth
  reachability only.
- **Some state is session-only.** Demonstration targets, alert rules, generated alerts and
  acknowledgements are held in memory and are lost on restart. Machine, shift, production
  and downtime records are persisted in Neon PostgreSQL.
- **No durable audit trail.** Alert acknowledgement is logged but not stored in a
  tamper-evident table.
- **No scheduler.** Alerts are evaluated only when a user runs the evaluation action.
- **No external notifications.** No email, SMS, webhook or Teams integration.

## Database

- **No unique index on (machine_id, production_date, shift_id).** The one-record-per-slot
  rule is enforced in the application layer, so concurrent submissions could race. A
  proposed index and its safety notes are in `docs/DATABASE_SCHEMA.md`.
- **Schema bootstrap, not migrations.** `NeonDatabaseInitializer` runs additive
  `CREATE TABLE IF NOT EXISTS` / `CREATE INDEX IF NOT EXISTS` statements. There is no
  versioned migration history, so future column changes must be applied deliberately with
  a backup.
- **No retention or archival policy.**

## Security and deployment

- **No role-based authorization.** All signed-in users share the same access.
- **No Content-Security-Policy.** Dashboard, analytics and report pages embed JSON
  payloads for Chart.js in inline scripts, so a CSP needs nonce-based script rules and a
  review of every page. The other baseline headers are applied.
- **Forwarded headers are configured for Azure App Service.** `UseForwardedHeaders` now
  trusts `X-Forwarded-For` / `X-Forwarded-Proto` with cleared known networks/proxies, which
  suits App Service's variable front-end IPs. For a different proxy or load balancer,
  re-check the trusted-proxy list before reusing this configuration.
- **Sign-in requires trusted-domain configuration.** The production app origin must be
  added to the Neon Auth trusted domains before users can sign in there.
- **Not deployed.** Azure App Service is the selected platform; see
  `docs/DEPLOYMENT_GUIDE.md`. Deployment awaits user approval.

## UI and accessibility

- **Chart accessibility is partial.** Canvases have descriptive labels and key figures are
  available as text and tables, but there is no complete data-table alternative for every
  chart.
- **No automated visual regression or accessibility audit.**
- **History views are capped.** Production and downtime history show the 50 most recent
  records, and the alert list is paginated; there is no dedicated archive browser.

## Quality process

- **No CI/CD pipeline.** Build, test and publish are run manually.
- **No browser automation suite.** HTTP-level rendering tests cover page availability, but
  JavaScript behaviour and layout are not asserted.
- **No load or penetration testing.**

## Demonstration data

- All plants, machines, production counts, downtime events, targets and thresholds are
  fictional examples. They are not Hyundai or any other company's data, and the targets
  are not official standards.
