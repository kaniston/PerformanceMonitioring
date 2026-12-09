# Neon data access

## Provider

The application uses Neon PostgreSQL through Npgsql. `DATABASE_URL` is read from the
process environment or from `.env.local` / `.env`; the local environment files are
ignored by git. Npgsql's pooled data source is registered once and shared by the
request-scoped repositories.

At startup the application creates the machine, shift, production-record and downtime
tables and their query indexes if they do not exist. The five fictional machines and
three sample shifts are inserted only when their IDs are absent. Existing records are
not overwritten.

## Repository implementations

The Neon implementations use parameterized SQL behind the existing repository
interfaces:

- `IMachineRepository`
- `IProductionRecordRepository`
- `IDowntimeRecordRepository`
- `IShiftRepository`

Production and downtime entries survive application restarts. The deterministic
`SampleDataProvider` remains the fallback when a date/shift has no entered production
records, so sample and entered records are never mixed within one date/shift calculation.
Demo targets, alert rules, alerts and acknowledgements remain process-local.

## Neon Auth

Managed Better Auth serves sign-up/sign-in. Its requests are proxied under
`/neon-auth/*` so its HTTP-only session cookie is first-party for this app. An ASP.NET
Core authentication handler checks that session with Neon Auth before protected MVC
pages render. Localhost is preconfigured as a trusted auth domain; production app
domains must be added to the production branch's Neon Auth domain allowlist.

All authenticated users currently have the same access; role-based authorization and
durable target/alert configuration are not implemented.
