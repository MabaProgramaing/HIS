# Database migrations — the squashed baselines (HIS-060, HIS-134, HIS-141, HIS-173, HIS-229, links 6–9)

`backend/src/Infrastructure/GreenLand.Persistence/Migrations/` holds **one baseline migration**
(`20261026171859_Baseline9`, its `.Designer.cs` and `ApplicationDbContextModelSnapshot.cs`) plus
whatever has been added after it. Everything before it has been squashed into it, in **nine links**:

| Link | Retired by | What it retired |
|---|---|---|
| 1 | HIS-060 | the 188 migrations from `20260823084408_InitialCreate` to `20260914202859_AddUserUiPreferences`, into `20260920173243_Baseline` |
| 2 | HIS-134 | that baseline plus Phase 15's 29 migrations, ending at `20260921212914_AddPharmacyBreakGlass`, into `20260922012142_Baseline2` |
| 3 | HIS-141 | that baseline plus Phase 16's 11 migrations, ending at `20260922165600_AddPatientLeaflets`, into `20260922175616_Baseline3` |
| 4 | HIS-173 | that baseline, the seven migrations after it **and one dated before it** (`20260913234330_AddPurchaseInvoiceGoodsReceiptLink`, which `main` created while this branch squashed without it), ending at `20260923201035_OutboxDeadLettering`, into `20260923204326_Baseline4`. **This link also fixed a defect — see "The fourth squash also fixed a defect" below.** |
| 5 | HIS-229 | that baseline plus the six migrations after it, ending at `20260925003458_JournalEntrySourceReferenceUnique`, into `20260925083141_Baseline5`. **The routine kind: no schema change and no defect fixed.** The folder had reached 455,205 lines across 15 files — 75.9 % of the compile budget — and one more migration would have crossed the 500,000-line trigger `MigrationsFolder_IsNotYetDueForARoutineSquash` fails at. It fired; this is the response. After: **143,417 lines across 3 files, 23.9 %.** |
| 6 | PR #94 | that baseline plus the seven migrations after it, ending at `20261004140236_BillingFinancialCoreDomainModel`, into `20261004141324_Baseline6`. **Due on both counts:** PR #94 took the folder to 912,027 lines across 34 files, past the 500,000 trigger *and* the 600,000 budget. Its nine `20260927*` migrations were also unusable: written before `main`'s `20260930` billing migrations, they re-created `SalesReturns` and failed on a production-shaped database with `relation "SalesReturns" already exists`. They were replaced by one migration generated from `main`'s snapshot (the last id retired here, carrying their two data backfills), verified on a database built from `main`'s chain and on an empty one, then squashed. After: **~160,000 lines across 4 files.** |
| 7 | PR #130 follow-up | that baseline plus the nine migrations after it, ending at `20261005185800_NotificationMessageKeys`, into `20261006074411_Baseline7`. **The routine kind: no schema change and no defect fixed.** PR #130 took the folder to 689,025 lines across 22 files, past the 500,000 trigger and the 600,000 budget. None of the nine carries raw SQL; only the six `pg_trgm` indexes were carried again. After: **162,237 lines across 4 files.** |
| 8 | PR #145 follow-up | that baseline plus the seven migrations after it, ending at `20261023043423_RehabOutcomeMeasures`, into `20261023053244_Baseline8`. **The routine kind: no schema change and no defect fixed.** The rehabilitation outcome measures took the folder to 582,494 lines across 18 files, past the 500,000 trigger and one migration short of the 600,000 budget (the trigger was already red on `main` at ~522,000). None of the seven carries raw SQL; only the six `pg_trgm` indexes were carried again. After: **166,737 lines across 4 files.** |
| 9 | Physiotherapy assessment | that baseline plus the seven migrations after it, ending at `20261026171632_PhysiotherapyAssessmentRecords`, into `20261026171859_Baseline9`. **The routine kind: no schema change and no defect fixed.** The physiotherapy assessment took the folder past the 500,000 trigger (~532,000 lines across 16 files). Of the seven, only `BillingPatientChargeBridge` carries raw SQL — two `UPDATE`s backfilling new columns from existing rows, nothing a new database needs; only the six `pg_trgm` indexes were carried again. After: **168,280 lines across 4 files.** |

Each link leaves behind the same three artefacts, and **they stay in the repository forever**:
together they are the only path from an old database to the current one, and the only record of what
the retired migrations did.

| File | Link | What it is |
|---|---|---|
| `deploy/legacy-migration-ids.txt` | 1 | the 188 retired ids, in order |
| `deploy/migrate-legacy-idempotent.sql` | 1 | `migrations script --idempotent` over those 188, generated *before* they were deleted (one hand edit, explained in its header) |
| `deploy/adopt-baseline.sql` | 1 | swaps those 188 history rows for the single `Baseline` row |
| `deploy/baseline-1-migration-ids.txt` | 2 | the 30 retired ids (`Baseline` + Phase 15's 29), in order |
| `deploy/migrate-baseline-1-idempotent.sql` | 2 | the same script over those 30, generated before they were deleted (no hand edit needed) |
| `deploy/adopt-baseline-2.sql` | 2 | swaps those 30 history rows for the single `Baseline2` row |
| `deploy/baseline-2-migration-ids.txt` | 3 | the 12 retired ids (`Baseline2` + Phase 16's 11), in order |
| `deploy/migrate-baseline-2-idempotent.sql` | 3 | the same script over those 12, generated before they were deleted (no hand edit needed) |
| `deploy/adopt-baseline-3.sql` | 3 | swaps those 12 history rows for the single `Baseline3` row |
| `deploy/baseline-3-migration-ids.txt` | 4 | the 9 retired ids (the mis-dated one, `Baseline3` + the seven after it), in order |
| `deploy/migrate-baseline-3-idempotent.sql` | 4 | the same script over those 9, generated before they were deleted |
| `deploy/adopt-baseline-4.sql` | 4 | swaps those 9 history rows for the single `Baseline4` row |
| `deploy/baseline-4-migration-ids.txt` | 5 | the 7 retired ids (`Baseline4` + the six after it), in order |
| `deploy/migrate-baseline-4-idempotent.sql` | 5 | the same script over those 7, generated before they were deleted |
| `deploy/adopt-baseline-5.sql` | 5 | swaps those 7 history rows for the single `Baseline5` row |
| `deploy/baseline-5-migration-ids.txt` | 6 | the 8 retired ids (`Baseline5` + the seven after it), in order |
| `deploy/migrate-baseline-5-idempotent.sql` | 6 | the same script over those 8, generated before they were deleted; on an existing database this is what applies PR #94's billing schema |
| `deploy/adopt-baseline-6.sql` | 6 | swaps those 8 history rows for the single `Baseline6` row |
| `deploy/baseline-6-migration-ids.txt` | 7 | the 10 retired ids (`Baseline6` + the nine after it), in order |
| `deploy/migrate-baseline-6-idempotent.sql` | 7 | the same script over those 10, generated before they were deleted |
| `deploy/adopt-baseline-7.sql` | 7 | swaps those 10 history rows for the single `Baseline7` row |
| `deploy/baseline-7-migration-ids.txt` | 8 | the 8 retired ids (`Baseline7` + the seven after it), in order |
| `deploy/migrate-baseline-7-idempotent.sql` | 8 | the same script over those 8, generated before they were deleted |
| `deploy/adopt-baseline-8.sql` | 8 | swaps those 8 history rows for the single `Baseline8` row |
| `deploy/baseline-8-migration-ids.txt` | 9 | the 8 retired ids (`Baseline8` + the seven after it), in order |
| `deploy/migrate-baseline-8-idempotent.sql` | 9 | the same script over those 8, generated before they were deleted |
| `deploy/adopt-baseline-9.sql` | 9 | swaps those 8 history rows for the single `Baseline9` row |

**A link costs two files in the deploy chain, not one** — an idempotent script and an adopt script,
alternating. That is why the chain is now **eighteen** scripts rather than four, and it is the number to
check against `deploy.yml` whenever a link is added.

## Why

Every migration's `.Designer.cs` is a full copy of the model. At 188 migrations the folder was
4.06 M lines and Roslyn needed more than 3 GB to compile `GreenLand.Persistence` — the production
box OOM-killed `csc` on every deploy, and no GC flag changes what the compiler's own bound trees
weigh. `MigrationBaselineTests.MigrationsFolder_StaysUnderTheLineBudget` fails at **600,000 lines**
so that this is caught while it is still cheap to fix.

**HIS-134 is the proof that the guard alone is not enough.** Phase 15 added 29 migrations, the
folder went back to **1,454,829 lines across 61 files**, and the budget guard had been failing
**unseen for thirty tasks** — because every task verified with a narrow `--filter` and never ran the
class. The prevention is in "Evidence" below, and it matters as much as the squash.

**HIS-141 is what it looks like when the guard is working.** Phase 16's eleven migrations took the
folder to **688,287 lines across 25 files**; the whole-suite run at the end of HIS-118 caught it the
day it crossed, the escalation named the remedy, and the squash to **140,571 lines across 3 files**
was routine maintenance rather than an incident. That is the difference the "a task's evidence is the
whole run" rule buys: this squash followed the breach by one task, the last one by thirty.

### Where 600,000 comes from

The budget is derived from three measured numbers, not chosen for being round (HIS-135):

| Number | What it is |
|---|---|
| **4.06 M lines** | where this actually broke — 188 migrations, Roslyn past 3 GB, `csc` OOM-killed on every deploy (HIS-060). The ceiling; everything else is margin. |
| **~49 k lines per migration** | measured: HIS-105's migration cost 48,989 lines — 48,880 of it the Designer file, a full copy of the model, plus 109 of actual schema change. It grows as the model grows. |
| **~8 migrations of headroom** | 600,000 less the 183,653 the folder holds after HIS-105, over that cost. Fewer later, since each Designer copy is bigger than the last. |

600,000 sits **6.8× below** the point where the compiler died, so the margin is real, and it makes a
squash routine maintenance roughly twice a year rather than an incident every second task.

**200,000 was not wrong when it was chosen** — the baseline was 117 k and a migration cost about 2 k
lines, so it represented a comfortable year. At ~49 k a migration it came to mean *one*, and a guard
that fires every other task is one people learn to work around. That is not hypothetical: the last
one sat failing, unrun behind a narrow `--filter`, for thirty tasks (HIS-134).

**When this guard trips it means "a routine squash is due", not "something is broken."** The recipe
is below and has been run twice. What it must not mean is raising the number again without
re-deriving it from the compile ceiling — that is the one response that throws the protection away.

## Which database is where

EF decides what to apply from `__EFMigrationsHistory`, not from the schema. A database can be at any
point along the chain, and each step below is a no-op on one that is already past it — which is what
lets the deploy run all four unconditionally.

1. **Fresh** (no history table): all six scripts do nothing, and the application's boot-time
   `Database.Migrate()` (in `Program.cs`) applies `Baseline3`. This is what CI and a new environment
   get.
2. **Somewhere in the 188 legacy migrations**: each pair applies in turn —
   `migrate-legacy-idempotent.sql` applies exactly the missing ones, `adopt-baseline.sql` collapses
   them to the `Baseline` row, `migrate-baseline-1-idempotent.sql` applies Phase 15,
   `adopt-baseline-2.sql` collapses to `Baseline2`, `migrate-baseline-2-idempotent.sql` applies
   Phase 16, `adopt-baseline-3.sql` collapses to `Baseline3`. `Migrate()` is then a no-op.
3. **At `Baseline` but before Phase 15** (the state HIS-060 left): the first two scripts are no-ops
   and the remaining four carry it to `Baseline3`.
4. **Mid-Phase-15**: `migrate-baseline-1-idempotent.sql` applies only the Phase 15 migrations it is
   missing, then `adopt-baseline-2.sql`, then link 3.
5. **At `Baseline2` or mid-Phase-16** (the state HIS-134 left, and what a box deployed during
   Phase 16 will be at): `migrate-baseline-2-idempotent.sql` applies only what it is missing, then
   `adopt-baseline-3.sql` swaps the 12 rows for one.

Every adopt script refuses to act on a history that has not reached its last retired id — a
half-migrated database must not be told it is complete. Running any of them twice is a no-op.

**The one ordering dependency worth naming**, and it now applies at every link:
`adopt-baseline-N.sql` must run *before* `migrate-baseline-N-idempotent.sql`. That script's first
section is baseline N's own `CREATE TABLE`s, guarded on baseline N being absent from the history — so
it is the adopt script inserting that row that makes the section skip. In the other order, an older
database would try to create a schema it already has.

## Deploy order

```
psql -f backend/deploy/migrate-legacy-idempotent.sql     # 1. catch up any legacy database
psql -f backend/deploy/adopt-baseline.sql                # 2. legacy history -> Baseline
psql -f backend/deploy/migrate-baseline-1-idempotent.sql # 3. catch up Phase 15
psql -f backend/deploy/adopt-baseline-2.sql              # 4. that history -> Baseline2
psql -f backend/deploy/migrate-baseline-2-idempotent.sql # 5. catch up Phase 16
psql -f backend/deploy/adopt-baseline-3.sql              # 6. that history -> Baseline3
dotnet ef migrations script --idempotent                 # 7. anything after Baseline3 — or simply
                                                         #    start the API, whose Migrate() does it
```

`.github/workflows/deploy.yml` runs steps 1–6 with `psql` inside the `postgres` container before it
starts the `api` container, and logs the history count before and after (HIS-102); the API's
boot-time `Migrate()` is step 7. **The workflow names every script literally**, so a new link means
editing both the `scp` source list and the `apply` calls — HIS-134's mid-task note was that
forgetting one would adopt baseline 1 and then hand the API only `Baseline2`.

## Adding a migration from now on

Exactly as before — a baseline is an ordinary migration to EF:

```
cd backend
dotnet ef migrations add <Name> -p src/Infrastructure/GreenLand.Persistence -s src/Presentation/GreenLand.API -c ApplicationDbContext -o Migrations --configuration Release
```

Never `--no-build`: the tool compiles the model it snapshots. Each new migration adds its own
Designer file (a full model copy), which currently costs about 49 k lines; see "Where 600,000 comes
from" above for how many that leaves.

## The fourth squash also fixed a defect, which the first three did not

HIS-060, HIS-134 and HIS-141 were all done for one reason: the folder had grown until
`GreenLand.Persistence` needed more than 3 GB to compile. **HIS-173 was due for that reason too** —
536,217 lines, 89.4 % of budget, one migration of headroom — **but it also repaired something that had
already shipped.**

When `main` was merged into `inventory` (`84b825ff`) it brought
`20260913234330_AddPurchaseInvoiceGoodsReceiptLink`, dated **13 September**. `inventory` had squashed
to `20260922175616_Baseline3` on **22 September** without it, because it had never been on this
branch. **EF applies migrations in id order**, so on an **empty** database the 13-September migration
ran *first*, and its opening `AddColumn` on `billing."PurchaseInvoices"` hit a schema Baseline3 had
not created yet:

```
Npgsql.PostgresException : 3F000: schema "billing" does not exist
```

**A fresh database could not be built at all**, and `Program.cs` migrates on every boot, so a new
deployment could not start. An existing database was unaffected — it already had the schema, so the
mis-dated migration applied harmlessly out of order, which is why nothing had noticed.

**The squash fixes it structurally**: a baseline is generated now, so its id is later than every id it
retires, and the mis-dated migration stops existing as a separate link. There is nothing left to sort
incorrectly.

**The lesson for the next merge from `main`:** a migration created on another branch keeps the date it
was written, not the date it arrived. If it predates this branch's current baseline it will sort
before it and be applied first on any new database. `MigrationBaselineTests` catches this — the
`AdoptScript_OnAnEmptyDatabase…` and `FreshDatabase_FromTheBaseline…` assertions are the ones that
fail — so **run the full `~MigrationBaseline` filter after every merge**, not just the build.

## When to squash, now asserted rather than remembered

There are two thresholds and both are tests:

* **`MigrationsFolder_IsNotYetDueForARoutineSquash` — 500,000.** The figure the standing rule already
  names. It **fails rather than warns**, because a signal nobody must act on is exactly what sat
  unnoticed behind a narrow `--filter` for thirty tasks (HIS-134). Roughly two migrations of room
  remain when it first speaks.
* **`MigrationsFolder_StaysUnderTheLineBudget` — 600,000.** Unchanged, and still 6.8× below the point
  where the compiler actually died.

## Never re-bloat the Designer files

* Do not restore retired migration files from git history "for reference" — the assembly would
  contain ids no history table has, and the compile-memory problem comes straight back.
  `MigrationsAssembly_StartsAtTheBaseline_AndContainsNoLegacyId` checks both links for this.
* Do not hand-edit `ApplicationDbContextModelSnapshot.cs` or a `.Designer.cs` file; regenerate.
* When `MigrationsFolder_StaysUnderTheLineBudget` trips, squash again with the same recipe:
  1. write the id list and generate the idempotent script **before deleting anything**;
  2. delete the migration files, `migrations add <NewBaseline>`;
  3. **carry over every schema object the model cannot express** — see the next section, this is the
     step that silently loses things;
  4. write `adopt-<newbaseline>.sql` keyed on the last id of the history being retired;
  5. extend `MigrationBaselineTests` with the new constants and a link in the chain, and add the two
     new scripts to `deploy.yml` — both the `scp` source list and the `apply` calls.

  Run the first time (HIS-060) this took hours. The third (HIS-141) and fourth (HIS-173) were each one pass to green:
  the recipe, the kept id lists and the schema-equivalence test are what make it routine.

## What a squash silently drops, and what caught it

A new baseline is generated **from the model**, so anything a retired migration created with raw SQL
is not in it. HIS-134 hit this immediately: six `pg_trgm` GIN indexes created by
`migrationBuilder.Sql` in `20260920184623_AddMedicationProductUnitsAndPreferences` (HIS-071), because
an expression index with `gin_trgm_ops` cannot be expressed in the EF model. Without them the
medication picker's `lower(name) LIKE '%term%'` is a sequential scan of the whole catalogue, and
nothing would have failed — the schema would simply have been slower.

They are hand-added to the current baseline's `Up()` with a comment saying why, and **every squash
has to carry them again** — HIS-134 for `Baseline2`, HIS-141 for `Baseline3`. **This is the one
legitimate hand edit to a generated migration**, and the only guard against forgetting it is
`FreshDatabase_FromTheBaseline_HasTheSchema_TheLegacyMigrationsProduce`, which is what found it.

HIS-141 asked the same question of the eleven migrations it retired: three carry raw SQL
(`AddDispenseLotAllocations`, `AddPharmacyQuantityUnits` twice) and **all three are data backfills**,
so none needed carrying. A database built from `Baseline3` has no rows for them to fix.

Data-only raw SQL is *not* carried over: the substitution-group backfill in the same migration exists
to fix rows that were already there, and a database built from the baseline has none.

## Evidence — why HIS-134 was needed at all

The budget guard worked. Nobody ran it. Thirty tasks in a row verified with a narrow
`--filter`, which is fast and which never touched `MigrationBaselineTests`.

**The rule from here: a task's evidence is the whole `GreenLand.Application.Tests` run, not a
filter.** A filter is fine while iterating; it is not evidence. The measured cost of the full run on
this box is **29–33 minutes** for ~2,675 tests, against roughly one minute for a typical filter. That
is the real trade-off, and it is worth it: two of the three things the full run found in HIS-104 and
HIS-134 had been broken for weeks, and both were found by tests that already existed and were green
when they were written.

If that cost is refused, the alternative that would actually have caught this is a **second, cheap
filter that every task runs in addition to its own**, covering the standing guards rather than the
task's feature:

```
dotnet test tests/GreenLand.Application.Tests -c Release --no-build \
  --filter "FullyQualifiedName~MigrationBaseline|FullyQualifiedName~WorkflowRunnerGuard|FullyQualifiedName~ExportColumnMapGuard|FullyQualifiedName~ConcurrencyToken|FullyQualifiedName~OutboxInSameTransaction|FullyQualifiedName~ChildInsert"
```

Those are the tests that exist to catch drift rather than to describe a feature, so they are exactly
the ones a feature-shaped filter misses.

## What proves a squash is faithful

`backend/tests/GreenLand.Application.Tests/Common/Persistence/MigrationBaselineTests.cs`, 17 tests:

* `MigrationsFolder_StaysUnderTheLineBudget` — the reason this document exists.
* `MigrationsAssembly_StartsAtTheBaseline_AndContainsNoLegacyId` — the assembly holds `Baseline2`
  first and none of either link's retired ids.
* `LegacyIdList_…` / `RetiredIdList_…` — each list is ordered, distinct, the right length, ends where
  its adopt script expects, sorts before its baseline, and the two links do not overlap.
* `LegacyScript_…` / `RetiredScript_…` — each idempotent script inserts exactly its own ids, never a
  baseline id, has one `START TRANSACTION … COMMIT;` segment per migration, and opens with the
  history table so a brand-new database can take it.
* `AdoptScript_UsesTheSameConstants_…` / `SecondAdoptScript_…` — the three constants in each adopt
  script match the assembly, the id list and the EF tool version.
* `FreshDatabase_FromTheBaseline_HasTheSchema_TheLegacyMigrationsProduce` — **the load-bearing one.**
  Two empty Postgres databases: one migrated from `Baseline2`, one carried along the entire chain
  (188 legacy migrations → adopt → 30 more → adopt). Their `information_schema`/`pg_catalog` dumps
  (schemas, tables, columns with type/nullability/precision/identity, defaults, constraints by
  definition, indexes by definition, sequences) must be equal as sets. Two things are deliberately
  not compared, because a table created whole and a table that grew by `ADD COLUMN` differ there and
  nowhere else: column *order*, and the constant DEFAULT a legacy
  `AddColumn(nullable: false, defaultValue: x)` left behind to backfill existing rows (the model
  never had a default, so a baseline's `CREATE TABLE` has none; a *function* default such as `now()`
  still has to match). Not-null constraint *names* are ignored too — Postgres 18 names them after the
  table as it was when the column was created and keeps the old name across a rename; nullability
  itself is compared on every column.
* `AdoptScript_OnADatabaseAtTheLastLegacyMigration_…` — the full chain from the end of the legacy
  history to `Baseline2`: one history row, nothing pending, boot-time `Migrate()` a no-op, and both
  adopt scripts idempotent.
* `AdoptScript_OnADatabaseTwoMigrationsBehind_…` — 186 legacy transactions → adopt does nothing → the
  full legacy script catches up → the rest of the chain → one row.
* `SecondAdoptScript_OnADatabaseMidPhase15_…` — the state this squash exists for: stopped two
  Phase 15 migrations short. The second adopt script must refuse it until the idempotent script has
  caught it up.
* `AdoptScript_OnAnEmptyDatabase_…` — both adopt scripts do nothing on an empty database;
  `Migrate()` then applies `Baseline2`.

The Postgres-backed facts skip (not fail) without a server, like every `[RequiresPostgresFact]`.
