# Testing against a real PostgreSQL

Most of the suite runs on SQLite in memory (`SqliteInMemoryFixture`, used by 398 test files across
every module). That stays as it is. A small number of inventory tests need a real PostgreSQL,
because they cover behaviour SQLite cannot reproduce at all.

## What needs it, and why

**`pg_advisory_xact_lock`.** SQLite cannot execute it, so `NoOpInventoryConcurrencyLock` is injected
into the shared fixture and *every* inventory test runs with serialization switched off. Every
`// Lock first, then read: reversing these two lines is exactly the double-allocation bug` comment in
the module was, until now, an assertion nothing checked.

`ReservationConcurrencyTests` checks it: eight callers race for ten units, two each, and exactly five
may be granted. Swapping the no-op lock back into `PostgresFixture` makes that test fail, which is
how we know it detects the thing it claims to.

Note that the two-caller version of the same test does **not** fail without the lock — two callers
usually serialise by luck. Contention has to be high enough that the race window cannot be missed.

**`DateTimeOffset` in `WHERE` and `ORDER BY`.** SQLite translates neither.
`SqliteDateTimeOffsetProbeTests` pins this, because it is the justification for twenty-two inventory
handlers materialising a whole table before filtering it in memory — `GET /inventory/analytics/kpis`
reads every row of `InventoryTransactions` on every call. If those probe tests ever start failing, EF
Core has gained the translation and the workarounds can be deleted.

## Before you push a filter server-side

Moving a `DateTimeOffset` filter into the `WHERE` clause breaks **every SQLite test that reaches that
code path**, not just the ones named after the handler. Trace transitive callers first.

This was learned the expensive way: pushing the date filter into `ReplenishmentPlanner` broke six
`InventorySeederTests`, because `InventorySeeder` calls the planner to generate demo suggestions.
A grep for tests mentioning `ReplenishmentPlanner` found none of them — the seeder sits in between.
Runtime was never at risk (the seeder is Development-only and runs against Postgres), but the test
suite went red for a reason that looked unrelated to the change.

So: `grep -rl "<TheThingYouChanged>" src/` to find callers, then find *their* tests, then migrate
every affected class to `PostgresFixture`.

## Running them

Tests marked `[RequiresPostgresFact]` **skip** when no server is reachable, so the suite still passes
on a machine with no database installed. A red suite that means "you have not installed Postgres"
just trains people to ignore red. CI should make the server present rather than rely on the skip.

Default connection: `Host=localhost;Port=5432;Username=postgres;Password=postgres`.
Override with `GREENLAND_TEST_POSTGRES` (omit the database — each fixture creates and drops its own).

Each `PostgresFixture` instance creates a uniquely named database, applies the schema with
`EnsureCreated()`, and drops it on disposal, so tests never see each other's rows.
`CreateScope()` opens an independent connection: two contexts on one connection are one Postgres
session, advisory locks are re-entrant within a session, and a concurrency test built that way would
pass while proving nothing.

## Local setup on Windows

```powershell
winget install --id PostgreSQL.PostgreSQL.18 --exact --silent `
  --override '--unattendedmodeui none --mode unattended --superpassword "postgres" --serverport 5432 --disable-components stackbuilder'
```

That matches `appsettings.Development.json` exactly, so the API runs against it with no config
change.

### Applying the migrations

```bash
dotnet tool install --global dotnet-ef
ASPNETCORE_ENVIRONMENT=Development dotnet-ef database update \
  --project src/Infrastructure/GreenLand.Persistence \
  --startup-project src/Presentation/GreenLand.API
```

All 175 migrations were applied cleanly against PostgreSQL 18.6 on 2026-09-06 — the first time this
had been verified. The result is 76 inventory tables, in per-module schemas:

| schema | tables |
|---|---|
| hr | 165 |
| inventory | 76 |
| emr | 73 |
| billing | 49 |
| pharmacy | 35 |
| workflow | 16 |
| shared | 12 |
| outbox / inbox | 1 each |

### Two environment quirks on a fresh machine

Both are leftovers from a different developer's setup and will stop the build before anything else
does:

- `NUGET_PACKAGES` may point at `F:\dev\nuget-packages`, a drive that does not exist. Point it at
  `%USERPROFILE%\.nuget\packages`.
- The SDK expects a fallback folder at
  `C:\Program Files (x86)\Microsoft Visual Studio\Shared\NuGetPackages`. If Visual Studio is not
  installed, create the directory empty.

Separately, on bare Windows Server the frontend's Jest run fails with a misleading
`Preset ../jest.preset.js not found`. The real cause is the `unrs-resolver` native module failing to
load for want of the VC++ runtime: `winget install Microsoft.VCRedist.2015+.x64`.

## Running the API locally

Redis is a **hard startup dependency**: `ConnectionMultiplexer.Connect` is resolved eagerly in
`AddInfrastructure`, so without it the API dies partway through seeding — after the roles and
bootstrap admin have been written. Redis has no current Windows build; Memurai is the maintained
drop-in (`winget install --id Memurai.MemuraiDeveloper`, runs as a service on 6379). Do not install
`Redis.Redis` from winget — that is the abandoned 2016 MSOpenTech port.

```bash
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5080 \
  dotnet run --project src/Presentation/GreenLand.API --no-launch-profile
```

Then `admin` / `admin123` (from `appsettings.Development.json`) at
`POST /api/v1/auth/login`.

`/health/live` should be Healthy. `/health/ready` reports **Degraded** on a fresh instance and that
is correct: the workflow heartbeat checks report "never ticked yet" rather than fabricating a healthy
answer they have no evidence for.
