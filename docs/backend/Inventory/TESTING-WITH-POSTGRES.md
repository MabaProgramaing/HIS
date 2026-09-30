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

Each `PostgresFixture` instance gets a uniquely named database and drops it on disposal, so tests
never see each other's rows. The schema is built once per process (`EnsureCreated()` into a
template); each test database is a `CREATE DATABASE ... TEMPLATE` clone of it -- see "How a
database reaches a test" below.
`CreateScope()` opens an independent connection: two contexts on one connection are one Postgres
session, advisory locks are re-entrant within a session, and a concurrency test built that way would
pass while proving nothing.

## How a database reaches a test (HIS-047)

A template clone is not cheap on a Windows disk: the 400-odd tables are a few thousand files, and
one `CREATE DATABASE ... TEMPLATE` takes 5-6 s with the server idle (measured 2026-09-12 on this
machine; the ubuntu CI runner clones in well under a second). The cost is not the bytes but the
fsyncs: with `fsync = on` every one of those files is synced once, at roughly 1.7 ms each here.
**When** they are synced is what decides whether a run is 18 minutes or 40, and whether anything
times out. Until HIS-047 every Postgres-backed test cloned on its own thread behind one global lock
with Npgsql's 30 s command timeout, and that is the `Npgsql TimeoutException` on `CREATE DATABASE`
every long run reported.

What the five measured runs taught, in order (all `~Inventory`, ~190 Postgres-backed tests among
900):

| run | shape | result |
|---|---|---|
| before | clone on the test thread behind a lock, drop on disposal | 29.5 min, 4 timeouts (HIS-036) |
| 1 | warm pool, drops on the test thread | 34 min, clean; 5 leaked databases (`ReportQueryShapeTests` never disposed) |
| 2 | one drop-worker thread | 25 min, but the worker died mid-run and 74 databases were left |
| 3 | one background drop at a time, overlapping the clones | 887/902: fifteen tests' own INSERTs hit the 30 s timeout behind checkpoints |
| 4 | drops in batches of twenty | 901/902, 41 min: 13 checkpoints over 5 s, 1,330 s between them, one of **385 s**, 780,000 files synced |
| 5 | **`STRATEGY FILE_COPY` clones, one background drop straight after the test** | **907/907, 17 m 47 s, no timeouts, no leftovers, longest checkpoint 2.9 s, 9,735 files synced** |

The mechanism, from the server log: `DROP DATABASE` forgets the dropped database's own pending
fsyncs and then forces an immediate checkpoint, which syncs every *other* file written since the
last checkpoint. A WAL_LOG clone (the default) pushes the template through shared buffers and leaves
its few thousand files pending; so every drop's checkpoint paid for whatever the pool had cloned
meanwhile, and a batch of twenty drops paid for the other nineteen -- during which every test's
INSERT and connection attempt waited. `STRATEGY FILE_COPY` copies and syncs each file inside the
`CREATE DATABASE` statement itself, on the pool's background thread, and leaves nothing pending: the
run's 571 checkpoints synced 9,735 files between them instead of 780,000.

The fixture now:

- **A warm pool.** `PostgresFixture.WarmPool` clones min(logical cores, 4) databases ahead of time on
  background threads, at most two at once, `STRATEGY FILE_COPY`, and starts a replacement the
  moment one is taken. A test takes a finished database; when the pool is empty it waits in-process
  for the next clone -- a wait with no timeout, not a command that can fail. A clone that does fail
  (server gone) is handed to the next taker as its exception, so a shrinking pool cannot leave a
  test waiting forever.
- **One drop at a time, in the background, straight after the test.** Disposal returns at once.
  Two drops in parallel measured 6.9 s against 1.1 s each; dropped immediately, a database's files
  are forgotten before any checkpoint reaches them.
- **Timeouts that fit the disk:** 180 s command timeout on the maintenance connection and on the
  test connections, 60 s connection-open timeout on the test connections, so a statement that is
  merely queued behind a checkpoint is waited for rather than reported.
- **`WITH (FORCE)` and a retry** on every drop; the drops still queued, the pool's unused databases
  and the template are dropped when the assembly's run finishes, from `PostgresAwareTestFramework`
  (`BeforeTestAssemblyFinishedAsync`). `AppDomain.ProcessExit` and the framework's own disposal were
  both tried first and both observed cut off within two seconds -- the host is already leaving.
- **A startup sweep** that removes only leftovers older than an hour. Database names carry their
  creation time (`greenland_test_{yyyyMMddHHmmss}_{id}`, templates
  `greenland_test_template_{stamp}_{pid}`) because `pg_database` records none; a second run on the
  same server has unconnected pooled databases by design, and the old "drop anything unconnected"
  sweep would have deleted them out from under it.
- **One template per assembly** comes from the template being a process-wide `Lazy`: xunit runs one
  process per test assembly, so no `[Collection]` attribute is needed to share it (and one would
  serialise the classes).

Still true: one database per test is a few thousand fsyncs per test, however they are scheduled. A
**test-only** server can run with `fsync = off` (and `full_page_writes = off`), the standard setting
for throwaway CI databases, and would remove that cost entirely; the fixture does not set it -- it is
the operator's server and possibly their development database too. The CI service container was
not given it either: the ubuntu runner already ran the set in 7 minutes with no timeouts.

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
