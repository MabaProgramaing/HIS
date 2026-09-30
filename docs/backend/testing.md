# Backend testing — where things are

- **Most of the suite** runs on SQLite in memory (`SqliteInMemoryFixture`, 398 test files across every
  module). Run it with `dotnet test backend/GreenLand.slnx -c Release`.
- **Inventory tests that need a real PostgreSQL** (`pg_advisory_xact_lock`, `DateTimeOffset` in
  `WHERE`/`ORDER BY`) use `PostgresFixture` and `[RequiresPostgresFact]`/`[RequiresPostgresTheory]`;
  they skip without a server. How the server is found, how a database reaches a test (the warm pool,
  timeouts, sweeps — HIS-047) and how to install Postgres locally:
  [`Inventory/TESTING-WITH-POSTGRES.md`](Inventory/TESTING-WITH-POSTGRES.md).
- **CI** (`.github/workflows/ci.yml`) runs the Domain, API and `~Inventory` Application tests against a
  `postgres:18` service container; the whole Application suite runs on manual dispatch.
- **Long local runs** (the `~Inventory` filter is ~18 minutes on a Windows disk) should be launched
  detached with a log file and a done marker, and left alone: building or running a second test host
  against the same `bin/` locks DLLs and starves the Postgres fixture.
