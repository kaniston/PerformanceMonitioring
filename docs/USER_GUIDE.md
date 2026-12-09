# User guide

## Signing in

Open `/Account/Login` and sign in or create an account through Neon Auth. Every
application page requires an authenticated session; anonymous requests are redirected to
the sign-in page. All signed-in users currently have the same permissions.

## Reading the dashboard

`/Dashboard` shows the selected production date and shift:

- KPI cards for Overall OEE, Availability, Performance, Quality, total/good/rejected
  production and total downtime.
- Machine-wise OEE and status against the demonstration target.
- Hourly production, downtime categories, loss breakdown and a seven-day trend.
- Shift comparison for the selected date and the five most recent alerts.

The badge in the page header tells you where the numbers come from:

| Badge | Meaning |
|---|---|
| **Sample data** | Deterministic fictional records, because no entered record exists for that date/shift |
| **Entered records** | Calculated only from records stored in Neon PostgreSQL |

If a **Data quality flag** banner appears, reported output implies performance above
100%. Performance is displayed capped at 100%; review the ideal cycle time and counts.

## Machine management

`/Machines` lists every asset with its production and downtime record counts.

- **Create** adds a machine; the code must be unique (case-insensitive) and 2–20 characters.
- **Edit** changes master data.
- **Activate / deactivate** controls whether the machine can receive new records.
- **Delete** is blocked for the five built-in demonstration machines and for any machine
  that already has production or downtime records. Deactivate those instead.

## Recording production

`/Production/Create` stores one record per machine / date / shift:

1. Select the machine, production date and shift.
2. Enter planned minutes, operating minutes and ideal cycle time (seconds per unit).
3. Enter total, good and rejected quantities. Good + rejected must equal total.
4. Save. The record is persisted in Neon PostgreSQL.

`/Production` lists the 50 most recent records. Use **Edit** on a row to correct a
record; the same validation rules apply and the machine / date / shift slot must remain
unique across all other records.

## Recording downtime

`/Downtime/Create` captures a stoppage inside the selected shift window:

- Start and end times must differ. If the end time is earlier than the start, the event
  is treated as crossing midnight.
- The event must fall within the shift; Shift C is overnight.
- Overlapping events for the same machine, date and shift are rejected so downtime is not
  double-counted.

`/Downtime` lists the 50 most recent events.

## Analytics

`/Analytics` accepts a date range (default last seven days, maximum one year) and
optional machine and shift filters:

- OEE, Availability, Performance and Quality trends with daily/weekly/monthly buckets.
- Machine comparison and shift comparison tables.
- Production analysis and target-versus-actual comparison.
- Loss analysis split into availability, performance and quality losses, with each row
  marked **recorded** or **estimated** and a methodology note.

The demonstration targets panel edits session values only. They are examples, not
official company targets, and reset when the application restarts.

## Alerts

`/Alerts` evaluates configurable thresholds against server-calculated date/shift metrics.

1. Choose an evaluation date and optional shift, then **Evaluate**.
2. Alerts are created for OEE, availability, performance, quality, downtime and rejection
   thresholds. Severity is Critical, Warning or Information.
3. An already-open condition is not duplicated. After acknowledgement, a still-failing
   condition can raise a new alert.
4. Filter by machine, shift, severity, date range and open/acknowledged state; results
   are paginated.

Alert rules and generated alerts are **session-only** demonstration state. There is no
background monitor and no email/SMS/webhook delivery.

## Reports and CSV

`/Reports` offers five report types: daily production, machine performance, shift
performance, downtime and OEE summary. Filter by date range, machine and shift.

- **Print** uses a dedicated print stylesheet.
- **Export CSV** downloads exactly the filtered rows shown on the page. Text cells are
  protected against spreadsheet formula injection, numbers use invariant formatting and
  the file starts with a UTF-8 BOM for Excel.

The dashboard also offers a CSV export of the current machine metrics.

## Health

`/health/ready` is anonymous and reports application readiness only
(database and auth reachability). It is not a machine-connectivity signal.
