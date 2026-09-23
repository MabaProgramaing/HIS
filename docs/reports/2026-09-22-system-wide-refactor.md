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
| Transactions / `IUnitOfWork` usage | NOT STARTED | |
| Financial code (Billing, Payroll) | NOT STARTED | Highest care; needs the Postgres suite |
| Data integrity / migrations from zero | BLOCKED | No PostgreSQL locally |
| N+1 and over-fetching | NOT STARTED | |

### Frontend

| Area | Status | Note |
|---|---|---|
| Everything | **BLOCKED** | No `node` on this machine; nothing can be verified, so nothing is changed |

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

1. **No PostgreSQL, node or docker on this machine.** The frontend half of the brief cannot be
   started, and roughly a third of the Application suite skips rather than runs. Everything here
   needs CI to confirm.
2. **No pull request opened.** `main` auto-deploys to the production box on push, so the branch is
   pushed but not merged.
