# System-wide refactor: working log and tracker

**Date started:** 2026-09-22
**Branch:** `refactor/system-wide` (off `main` at `64720120`)
**Scope:** whole codebase, incremental and behavior-preserving — see the brief in the session
that opened this file. Not merged; `main` triggers `deploy.yml`, so this stays reviewable.

---

## Verification available on this machine

Stated up front because it bounds every claim below.

| Tool | Status | Consequence |
|---|---|---|
| .NET SDK 10.0.401 | Installed this session at `~/.dotnet` (not on `PATH`) | Backend builds and tests run locally |
| `node` / `npm` | **Absent** | `frontend/` cannot be built, linted or unit-tested here at all |
| `docker` | **Absent** | Images and the compose stack cannot be exercised |
| PostgreSQL | **Absent** | `[RequiresPostgresFact]` tests **skip**, they do not run |

Local baseline, unchanged by this work: **Domain 1722 passed**, **API 24 passed**, Release build
**0 errors**. The Postgres-backed and frontend suites are CI's job (`.github/workflows/ci.yml`,
self-hosted runner with a `postgres:18` service). Nothing below claims verification it did not get.

---

## Tracker

`VERIFIED` means built, tested and pushed. `REVIEWED` means read end to end and found sound —
no change needed, which is a result.

### Backend

| Area | Status | Note |
|---|---|---|
| Authorization — request permission coverage | **VERIFIED** | 1 real hole closed, assembly-wide guard added |
| Authorization — controller `[Authorize]` coverage | **REVIEWED** | Only `AuthController` lacks a class-level attribute, correctly: each authenticated action carries its own, anonymous ones are rate-limited |
| Authorization — self-scoped requests | **VERIFIED** | All 35 read individually before marking |
| Domain — enum switch exhaustiveness | **VERIFIED** | One throwing getter fixed, 15 unit tests added |
| Persistence — raw SQL | **VERIFIED** | Patient merge is parameterised; identifier quoting hardened |
| API — action naming | **VERIFIED** | Two actions were hiding `ControllerBase.Request` |
| Build hygiene — warnings | **VERIFIED** | 59 → 11; all documentation warnings gone |
| Test determinism | **VERIFIED** | One flaky ordering test fixed |
| Transactions / `IUnitOfWork` usage | **REVIEWED** | Commits on a success Result, rolls back on a failure Result *and* on an exception, and runs in place when already inside a transaction. Only two commands opt out (`ISkipTransaction`), both correctly — a failed login must still persist its lockout counter |
| Error handling / silent catches | **REVIEWED** | 452 catch blocks swept; all but 25 are the established "domain exception → Result.Failure". Of those 25, one was a real silent failure (fixed), the rest are deliberate and documented |
| N+1 and over-fetching | **VERIFIED** | 21 awaited DB calls inside loops reviewed; one real N+1 fixed, the rest bounded by tree depth, import series or approval-chain length |
| Data integrity — soft delete vs unique indexes | **BLOCKED** | Real defect, proven below; the fix is a schema migration and there is no PostgreSQL here to validate one |
| Data integrity — optimistic concurrency | **REVIEWED** | 413 of 425 auditable entities declare `RowVersion` as a concurrency token; the 12 that do not are append-only records or delete-then-insert child rows that are never updated in place |
| Data integrity — decimal precision | **REVIEWED** | 354 of 356 decimal properties carry explicit precision. `MedicationOrder.DoseValue` maps to unconstrained `numeric`, which on PostgreSQL keeps whatever precision was entered — for a clinical dose that is the safer default, not a gap. `SupplierQuotation.NetTotal` is computed and has no column |
| Financial code (Billing, Payroll) | PARTIALLY REVIEWED | Precision and concurrency checked above; the calculation paths still need the Postgres suite |
| Migrations | **BROKEN on `main`** | A pre-baseline migration is stranded in front of the baseline; a fresh database cannot be built. Two guard tests fail and CI does not run them. See the top of this report |

### Frontend

| Area | Status | Note |
|---|---|---|
| Everything | **BLOCKED** for changes | No `node` on this machine: nothing can be compiled, linted or tested, so nothing is changed |
| Disconnected capabilities | **REVIEWED** (static) | 1722 service methods swept across all nine projects; 33 have no caller in any app or template. Listed below |
| Audit-log coverage | **REVIEWED** | Activity log covers Inventory 98% and Pharmacy 100%, HR 10%, the rest 0% — but three separate audit mechanisms exist and the others use them. Written up below as a product question |
| Subscription lifetime / leaks | **REVIEWED** (static) | No genuine leak found. 2097 `.subscribe(` sites, but the ones that matter are zero: **no component subscribes to a root-provided service's stream without teardown**. The 56 that take a subscription directly on a long-lived source are all a component's own `form.valueChanges` or its own `ActivatedRoute.paramMap`, both of which are destroyed with the component. The codebase is signal-based, which is why |

---

## What changed, and why it mattered

### 1. A patient's chart banner was readable by every signed-in user

`AuthorizationBehavior` gates a request only when it implements `IRequirePermission`; anything else
passes through. `GetPatientChartContextQuery` implemented nothing, so the banner — open encounter,
ward/room/bed, active allergies, outstanding safety counts — was readable **by patient id, by any
authenticated account**: a storekeeper, an HR clerk, a pharmacy technician. Its three siblings
(`GetPatientById`, `SearchPatients`, `FindDuplicateCandidates`) all require `emr:patients:read`, so
it now requires the same code rather than a new one, and no role configuration moves.

Commit `6c23a63b`.

### 2. The same class of hole, closed for good

That was the second occurrence: `InventoryListFacilityScopeTests` exists because the whole inventory
feature once shipped with no permission markers at all. The guard it added covered inventory only.

An audit of all **1775** MediatR request types found 36 without a permission. Thirty-five were
legitimate and were read individually to confirm it: sign-in and the pre-authentication exchanges
(login, refresh, forgot/reset password, the passkey login pair) and requests that read their subject
from `ICurrentUserService.UserId` rather than from the request — my notifications, my sessions, my
passkeys, my saved report filters, my UI preferences. Two more earn the same status for a different
reason: `ListReportsQuery` filters its own output by the caller's permissions, and
`ResolvePharmacyScanQuery` is a router that re-dispatches to three permission-gated queries without
reading anything itself.

`ISystemDispatchedRequest` already existed for "no caller to check", and its own doc comment said the
guard depended on every request declaring one mode or the other. `ISelfScopedRequest` completes that
set, and `PermissionCoverageTests` now enforces it across the assembly.

A second test rejects a request declaring two modes at once — it caught three HR/Workflow requests
mis-marked during this very change, by simple-name collision across the three parallel notification
features.

Commit `5420b8a9`.

### 3. A test that was deciding by coin toss

`Inbox_IsMine_NewestFirst` seeded four notifications with staggered timestamps — and `Seed` never
used the timestamp it was passed, because the entity stamps its own. All four rows therefore landed
in the same millisecond, and the inbox orders by Guid v7 id, which encodes time only to the
millisecond and randomises the rest. Measured on an unmodified checkout: **four failures and two
passes in six runs.**

Ordering by `CreatedAt` instead was tried and reverted — SQLite refuses a `DateTimeOffset` in
`ORDER BY` outright, so the comment claiming as much was right. Spacing the writes past a
millisecond boundary orders them through the exact mechanism production uses, and cannot race the
other way: load only widens the gap.

Commit `a48a6c13`.

### 4. Two actions were hiding the HTTP request object

`PatientMergesController` and `RecordCorrectionsController` each had a POST action named `Request`,
hiding the inherited `ControllerBase.Request`. Inside either class, the name no longer referred to
the incoming `HttpRequest`, so reaching for a header, the path or the caller's IP would silently bind
to the action's method group instead. Renamed to `Submit`; routing comes from the class `[Route]` and
a bare `[HttpPost]`, and the frontend calls both by URL string rather than a generated client, so no
contract moves.

Commit `825c0d19`.

### 5. A domain getter that threw on data it could legally be given

`ItemClassification.SuggestedCountIntervalDays` switched over every *declared* ABC/VED combination and
nothing else. An enum field holds any integer, so a class value from a schema this build does not
know comes back as one — and threw `SwitchExpressionException` out of a property getter, failing the
whole projection that touched the row rather than that one value. Confirmed by removing the fallback
again with the new tests in place: *"Non-exhaustive switch expression failed to match its input.
Unmatched value was (99, )"*.

Unrecognised is unclassified, which the property already promises to answer with `null`. The cadence
table had no unit coverage at all — its only tests are `[RequiresPostgresFact]` integration tests that
skip without a database — so 15 unit tests now read the cadences off the specification.

Commit `0842804b`.

### 6. The build printed 59 warnings, so nobody read any of them

Two that mattered were sitting in that noise: the `EF1002` on the patient merge and the `CS8509`
above. Now 11, none of them documentation.

- **`EF1002`, patient merge.** Not injectable: both patient ids travel as `{0}`/`{1}` and reach the
  server as `DbParameter`s; the only interpolated text is the table and column name read from the EF
  model. Identifiers cannot be parameterised, so the analyzer cannot tell the difference. Suppressed
  at the one statement with the reason beside it, and `Quote()` now doubles embedded quotes.
  Commit `4ab1d4e7`.
- **32 discarded explanations.** Written as `///` on record positional parameters, where C# does not
  accept them — the compiler discarded every one, so they reached neither the XML nor IntelliSense.
  Kept as ordinary comments, in place. Commit `91379b88`.
- **12 broken doc cross-references.** All accurate but unqualified; repaired rather than deleted.
  Two shapes cannot be linked at all (`paramref` at type level, and the Application layer pointing at
  `GenericRepository`, which lives in Infrastructure and is deliberately not referenced) and now say
  so with `<c>`. Commit `f97e03e2`.

---

## Read this first: the migration history cannot build a fresh database

**This is on `main`, not on this branch. Nothing here caused it and nothing here fixes it — it needs
a database in front of someone.** The repository's own tests already say so; CI does not run them.

`20260913234330_AddPurchaseInvoiceGoodsReceiptLink` is still in the migrations assembly and sorts
**before** `20260920173243_Baseline`. EF applies pending migrations in id order, so on an empty
database it runs first, and it does this:

```csharp
migrationBuilder.AddColumn<Guid>(
    name: "PurchaseInvoiceReferenceId", schema: "billing", table: "PurchaseInvoices", ...);
```

against a `billing.PurchaseInvoices` that the Baseline has not created yet.

The history is internally inconsistent, which is what makes it more than a stray file:

| | has `PurchaseInvoiceReferenceId` |
|---|---|
| `20260913234330_AddPurchaseInvoiceGoodsReceiptLink` — `Up()` and Designer | **yes** |
| `20260920173243_Baseline` — `Up()` and Designer | **no** |
| all four post-baseline pharmacy migrations' Designers | **no** |
| `ApplicationDbContextModelSnapshot` (current model) | **yes** |
| `PurchaseInvoice` entity | **yes** |
| `deploy/legacy-migration-ids.txt` (the 188) | **not listed** |

That reads as: the baseline was cut from a model that did not have the billing change, the billing
branch was merged back afterwards, and its migration was left stranded in front of the baseline
instead of being folded into it.

**Consequences.** A fresh database fails outright — the column is added to a table that does not
exist yet. An existing, already-adopted database is **not** affected: `adopt-baseline.sql` returns at
its second guard (`the baseline row is already there -> nothing happens`) and never touches the
history again, so the stranded migration keeps whatever row it has. That is also why `main` has
deployed repeatedly since the squash without anyone noticing — the broken path is provisioning a new
environment, not upgrading the existing one.

**Why nobody has seen it.** Two guard tests fail today, and both are invisible to CI:

```text
MigrationsAssembly_StartsAtTheBaseline_AndContainsNoLegacyId
  Expected: "20260920173243_Baseline"
  Actual:   "20260913234330_AddPurchaseInvoiceGoodsRec"...

MigrationsFolder_StaysUnderTheLineBudget
  ... holds 330,726 lines across 13 files; the budget is 200,000.
```

`ci.yml` runs the Application suite as `--filter "FullyQualifiedName~Inventory"`, and these live in
`GreenLand.Application.Tests.Common.Persistence`. They only run on a manual dispatch with
"full tests". The tests written to keep HIS-060 honest have therefore never been consulted since.

**What it needs** (all of it wants a PostgreSQL session, so none of it is done here):

1. Decide whether production already has `billing.PurchaseInvoices.PurchaseInvoiceReferenceId`.
2. Fold the column into the baseline and delete the stranded migration, or re-cut the baseline from
   the current model — then run the two `[RequiresPostgresFact]` tests in `MigrationBaselineTests`,
   which compare a from-baseline schema against a from-legacy one and exercise the adopt script on a
   database at, behind and past the last legacy migration. They are the check that matters.
3. The folder is over its 200,000-line budget at 330,726 across 13 files, because every Designer is
   a full model copy. The test's own advice is another squash, not a bigger number.
4. Make CI run these. A guard nobody runs is not a guard. Widening the filter will turn CI red until
   1–3 are done, which is the correct colour for the current state but is the owner's call to make.

---

## The one that needs a decision: soft-deleted rows hold their unique codes forever

**This is the most consequential thing found so far, and it is not fixed, because fixing it is a
schema migration across every module and there is no database here to validate one against.**

Deleting is soft everywhere: `AuditableEntitySaveChangesInterceptor` turns a delete into
`IsDeleted = true`, and a global query filter hides the row. But a unique index does not know that.
The row is gone from every screen and still owns its code.

Reproduced directly against the real model (probe run and then removed):

```text
PROBE visible rows after soft delete: 0
PROBE RESULT: code reuse BLOCKED -> SQLite Error 19: 'UNIQUE constraint failed: UnitsOfMeasure.Code'
```

So a user deletes unit of measure `EA`, cannot see it anywhere, creates `EA` again, and is told it
already exists. There is no screen that will show them the row holding the name, and no way to
release it.

Pharmacy already solved this, on every one of its unique indexes:

```csharp
builder.HasIndex(x => x.Code).IsUnique().HasFilter("\"IsDeleted\" = false");
```

The split is near-total, which is what makes it a pattern that was established and never applied
backwards rather than a per-table judgement:

| Module | Unique indexes without the filter | With it |
|---|---:|---:|
| Inventory | 58 | 0 |
| Hr | 45 | 7 |
| Billing | 37 | 1 |
| Emr | 19 | 0 |
| Shared | 8 | 0 |
| Workflow | 8 | 0 |
| Integration | 2 | 0 |
| **Pharmacy** | **0** | **31** |
| **Total** | **177** | **39** |

**Why it is not done here.** Adding the filter only ever *relaxes* a constraint, so it cannot fail
against existing data — but it still rewrites 177 unique indexes across every table that matters, on
a system where a push to `main` deploys itself, days after the migration history was squashed to a
single baseline (HIS-060). Generating a migration that cannot be applied or tested once on this
machine, and letting the deploy be the first time it runs, is precisely the "casual schema change"
the brief rules out. It wants a session with a database.

**Recommended shape when someone has one:** apply `HasFilter("\"IsDeleted\" = false")` to the
remaining 177, generate one migration, apply it to a restored copy of production, and check the
index list and row counts before and after. Worth pairing with a convention test — the same shape as
`PermissionCoverageTests` — so the next module cannot repeat it.

---

## Capabilities that are built and unreachable

Swept every `*.service.ts` method in the workspace (1722 of them) against every `.ts` and `.html`
file in every project, so a method used by another app or from a template counts as used. **33 have
no caller anywhere.** Inventory has none, which is what that count looks like once someone has been
through it — the 2026-09-06 report closed eighteen there.

Nothing here is changed, for one reason: there is no `node` on this machine, so any screen written
to close these gaps could not be compiled, let alone run. Writing Angular blind and pushing it is
exactly the "never push broken code" rule. These are handed over instead.

### The pharmacy order queue is missing three actions it already has ends for

`PUT /pharmacy/orders/{id}/medication`, `/location` and `/priority` all exist in
`PharmacyDispensingController`, and `queue.service.ts` has `resolveMedication()`, `assignLocation()`
and `setPriority()` pointing at them. No screen calls any of the three. `setPriority` is the one that
stings: the implementation plan lists prescriber-set urgency as a known gap *because* the EMR order
carries no priority, and names `SetOrderPriorityCommand` as how the pharmacy re-grades it — which is
the method nothing calls.

Also unreachable in the same service: `openClarifications()`, `dispensableLots()`,
`verificationHistory()`.

### Clinical interventions can be closed but never opened

`POST /pharmacy/interventions` exists (`ClinicalPharmacyInterventionsController.Record`), and
`queue.service.ts` has `recordIntervention()`. Nothing calls it. The interventions page calls
`recordInterventionOutcome()`, so the screen can record the outcome of an intervention that the UI
offers no way to create. Spec §32's intervention loop is open at the start.

### The feature-flag mechanism is entirely inert

`ApiConfigService.isFeatureEnabled(flag)` reads `config.featureFlags`. Nothing calls it, and no
environment file anywhere sets `featureFlags`. A model field, a reader and zero producers and zero
consumers — either wire it or delete it; leaving it invites someone to add a flag and wonder why
nothing responds to it.

### The rest

| Project | Uncalled service methods |
|---|---|
| `his-hr` (10) | `interview.reschedule`, `benefits.updatePlan`, `candidate.deleteDocument`, `competency.listAssessments`, `credential.markExpired`, `insurance.updateProvider`, `insurance.updatePlan`, `roster.listEntryChangeLog`, `salaryStructures.updateBand`, `salaryStructures.updateStepAmount` |
| `his-emr` (6) | `adt.listActiveAdmissions`, `anatomicalFinding.linkDiagnoses`, `clinicalNote.listForEncounter`, `diagnosis.listForEncounter`, `intakeOutputRecord.getTotals`, `laboratoryResult.listForOrder` |
| `his-pharmacy` (11) | the eight above plus `compounding.formula`, `controlled.assignOwner`, `products.preferred`, `stock.forget`, `stock.worklistCounts` |
| `his-workflow` (2) | `reassignTask`, `startInstance` |
| `his-shared` (4) | `isFeatureEnabled`, `apiClient.postFormData`, `apiClient.put`, `apiClient.patch` |

The `his-hr` group is the one to read first: six of those ten are **update** methods
(`updatePlan`, `updateProvider`, `updateBand`, `updateStepAmount`, `reschedule`), which means those
records can be created through the UI and then not corrected through it.

`apiClient.put`/`patch` being unused is worth a second look rather than a deletion — plenty of
services call `apiClient.put` via their own wrappers, so this may be the sweep's one soft spot.

---

## The activity log covers two modules out of eight

`IAuditableAction` is an opt-in: a command that implements it gets one `AuditLog` row after it
succeeds, and one that does not is simply absent from the activity log. Counting commands that
implement `ICommand`:

| Module | Commands | In the activity log |
|---|---:|---:|
| Inventory | 189 | 186 (98%) |
| Pharmacy | 55 | 55 (100%) |
| Hr | 490 | 51 (10%) |
| Billing | 107 | 0 |
| Emr | 168 | 0 |
| Shared | 28 | 0 |
| Workflow | 18 | 0 |
| **Total** | **1060** | **292 (27%)** |

This is stated carefully, because "Emr and Billing are unaudited" would be wrong. There are three
separate mechanisms and the other modules use the other two: `IAuditService` writes append-only
**security** events on their own DbContext, deliberately outside the caller's transaction so a
failed operation still leaves a record — EMR uses it for break-glass and for sensitive patient
reads, Billing for reopening a fiscal year or period, and Shared for 22 account and role events.
Workflow writes `WorkflowAuditEvent` rows directly. Clinical records additionally carry their own
provenance, and record corrections and patient merges are first-class entities rather than log
lines.

So the question is not "is this audited" but **"is the cross-entity activity log meant to be
universal?"** Inventory and Pharmacy answered yes for themselves and wired it through nearly every
command; HR answered yes for 51 of 490; the rest never opted in. If the answer is yes, the gap is
large and mechanical. If the log is meant to be a stock-and-medicine ledger, the current state is
correct and HR's 51 are the anomaly. Either way it is a product decision about what the activity
screen promises, so it is recorded rather than acted on.

---

## Findings recorded, deliberately not changed

- **22 handlers order by a `DateTimeOffset`.** SQLite rejects that in `ORDER BY`, so none of them can
  ever be covered by a `SqliteInMemoryFixture` test — the first person to try gets a hard
  `NotSupportedException` that looks like their own mistake. They are correct on PostgreSQL, so
  production is fine and nothing is changed; this is a note for whoever writes that test.
- **Three parallel notification features.** `Features/Notifications` (over `WorkflowNotification`),
  `Features/Hr/Notifications` (over a separate `Notification` entity) and
  `Features/Workflow/Notifications` (over `WorkflowNotification` again) carry colliding type names
  — `MarkNotificationReadCommand`, `ListMyNotificationsQuery`, `GetMyNotificationPreferencesQuery`
  each exist twice. Consolidating them is a product-visible decision about which inbox is *the*
  inbox, not a refactor, so it goes to the owner rather than being taken here.
- **`CS8629`/`CS8620` in HR query handlers.** Nullability complaints inside expression trees, where
  the flagged `.Value` is translated to SQL and never evaluated in C#. Rewriting them risks changing
  the generated SQL for no runtime benefit, so they stay until someone has a database to compare
  against.

---

## Blockers for the owner

1. **The migration history cannot build a fresh database** (top of this report). Highest priority,
   pre-existing on `main`, and it needs a PostgreSQL session to fix safely.
2. **The soft-delete / unique-index defect needs the same session.**
3. **No PostgreSQL, node or docker on this machine.** The frontend half of the brief cannot be
   started, and roughly a third of the Application suite skips rather than runs. Everything here
   needs CI to confirm.
4. **33 built-and-unreachable capabilities**, above — each needs a screen, and screens need a
   machine with `node`.
5. **No pull request opened.** `main` auto-deploys to the production box on push, so the branch is
   pushed but not merged.
