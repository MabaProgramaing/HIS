# Database migrations — the squashed baseline (HIS-060)

`backend/src/Infrastructure/GreenLand.Persistence/Migrations/` holds **one baseline migration**
(`20260920173243_Baseline`, its `.Designer.cs` and `ApplicationDbContextModelSnapshot.cs`) plus
whatever has been added after it. The 188 migrations that came before it
(`20260823084408_InitialCreate` … `20260914202859_AddUserUiPreferences`) are no longer in the
assembly. They live on as two files under `backend/deploy/`:

| File | What it is |
|---|---|
| `deploy/legacy-migration-ids.txt` | the 188 legacy ids, in order — the historical record |
| `deploy/migrate-legacy-idempotent.sql` | `dotnet ef migrations script --idempotent` over those 188, generated *before* they were deleted (one hand edit, explained in its header): carries any database that is behind up to the last legacy migration, and does nothing on one that is already there |
| `deploy/adopt-baseline.sql` | swaps the 188 legacy rows in `__EFMigrationsHistory` for the single baseline row — only on a database that is exactly at the last legacy migration |

## Why

Every migration's `.Designer.cs` is a full copy of the model (~42 k lines for this one). With 188
of them the folder was 4.06 M lines and Roslyn needed more than 3 GB to compile
`GreenLand.Persistence` — the production box OOM-killed `csc` on every deploy, and no GC flag
changes what the compiler's own bound trees weigh. The squash took the folder to ~117 k lines;
`MigrationBaselineTests.MigrationsFolder_StaysUnderTheLineBudget` fails the build of the test
project's run at 200 k so this cannot creep back one migration at a time.

## Which database is where

EF decides what to apply from `__EFMigrationsHistory`, not from the schema. After the squash there
are three kinds of database, and each is handled without re-running a single legacy migration:

1. **Fresh** (no history table): the application's boot-time `Database.Migrate()` (in
   `Program.cs`) applies the baseline. Nothing else to do. This is what CI and a new environment get.
2. **At the last legacy migration** (`20260914202859_AddUserUiPreferences` is in the history):
   run `adopt-baseline.sql`. It deletes the legacy rows and inserts the baseline row; EF then sees
   the database as up to date and applies only migrations newer than the baseline.
3. **Behind the last legacy migration** (the production box at whatever point it stopped): run
   `migrate-legacy-idempotent.sql` first — it applies exactly the missing legacy migrations, each in
   its own transaction — then `adopt-baseline.sql` as in (2).

`adopt-baseline.sql` is safe to run in every case: it does nothing when the history table is
missing, when the baseline row is already there, or when the last legacy row is *not* there (a
half-migrated database must not be told it is complete). Running it twice is a no-op.

## Deploy order

```
psql -f backend/deploy/migrate-legacy-idempotent.sql   # 1. catch up any legacy database (no-op if current)
psql -f backend/deploy/adopt-baseline.sql              # 2. swap the legacy history for the baseline row
dotnet ef migrations script --idempotent               # 3. everything after the baseline — or simply start
                                                       #    the API, whose Migrate() applies the same thing
```

`.github/workflows/deploy.yml` runs steps 1 and 2 with `psql` inside the `postgres` container
before it starts the `api` container; the API's boot-time `Migrate()` is step 3. Both scripts stay
in the repository forever: they are the only path from a pre-baseline database to the current one,
and they are also the historical record of what the 188 migrations did.

## Adding a migration from now on

Exactly as before — the baseline is an ordinary migration to EF:

```
cd backend
dotnet ef migrations add <Name> -p src/Infrastructure/GreenLand.Persistence -s src/Presentation/GreenLand.API -c ApplicationDbContext -o Migrations --configuration Release
```

Never `--no-build`: the tool compiles the model it snapshots. Each new migration adds its own
Designer file (a full model copy); that is normal and the line budget allows a year or so of them.

## Never re-bloat the Designer files

* Do not restore the old migration files from git history "for reference" — the assembly would
  contain ids the history table no longer has, and the compile-memory problem comes straight back.
* Do not hand-edit `ApplicationDbContextModelSnapshot.cs` or a Designer file; regenerate.
* When `MigrationsFolder_StaysUnderTheLineBudget` trips, squash again with the same recipe:
  generate the idempotent script and the id list *before* deleting anything, delete, `migrations add
  <NewBaseline>`, write a new `adopt-<newbaseline>.sql` keyed on the last id of the history being
  retired, and extend `MigrationBaselineTests` so the new constants are checked.

## What proves the squash is faithful

`backend/tests/GreenLand.Application.Tests/Common/Persistence/MigrationBaselineTests.cs`:

* `FreshDatabase_FromTheBaseline_HasTheSchema_TheLegacyMigrationsProduce` — two empty Postgres
  databases, one migrated from the baseline, one built by the legacy script; their
  `information_schema` / `pg_catalog` dumps (schemas, tables, columns with type/nullability/
  precision/identity, column defaults, constraints by definition, indexes by definition, sequences)
  must be equal as sets. Two things are deliberately not compared, because a table created whole and
  a table that grew by `ADD COLUMN` differ there and nowhere else: column *order*, and the constant
  DEFAULT a legacy `AddColumn(nullable: false, defaultValue: x)` left behind to backfill existing
  rows (the model never had a default, so the baseline's CREATE TABLE has none; a *function* default
  such as `now()` still has to match). Not-null constraint *names* are ignored too — Postgres 18
  names them after the table as it was when the column was created and keeps the old name across a
  rename; nullability itself is compared on every column.
* `AdoptScript_OnADatabaseAtTheLastLegacyMigration_…` — legacy script → adopt → one history row,
  nothing pending, boot-time `Migrate()` is a no-op, and adopting twice changes nothing.
* `AdoptScript_OnADatabaseTwoMigrationsBehind_…` — the first 186 legacy transactions → adopt does
  nothing → the full legacy script catches up → adopt → one row.
* `AdoptScript_OnAnEmptyDatabase_…` — adopt on an empty database does nothing; `Migrate()` then
  applies the baseline.
* The plain facts pin the constants: the assembly starts at the baseline and holds no legacy id;
  the id list is 188 ordered, distinct ids ending at the last legacy one; the legacy script inserts
  exactly those ids and never the baseline; the adopt script's three constants match.

The Postgres-backed facts skip (not fail) without a server, like every `[RequiresPostgresFact]`.
