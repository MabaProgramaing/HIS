# Inventory: closing the orphaned capabilities, and getting onto a real database

**Date:** 2026-09-06
**Branch:** `inventory` (574 commits ahead of `main`, never merged)
**Supersedes on two points:** `2026-09-03-inventory-state.md` and `inventory-status-en.pdf` (2026-08-29)

---

## What this session changed

### 1. Every orphaned capability now has a screen

The 2026-09-03 report said *"Frontend feature coverage — Complete: every backend capability has a
screen."* That was not true. Eighteen frontend service methods called a tested endpoint and were
referenced by no page at all, plus one endpoint (`putaway-suggestion`) had no client method to be
unused. **The count is now zero**, verified by sweeping every `*.service.ts` method against the rest
of the app.

| Capability | Where it landed |
|---|---|
| `acceptSuggestion` | Row action on Replenishment → raises the draft requisition and navigates to it |
| `reduceLine` / `cancelLine` | Row actions on a requisition's lines — this is what makes an approval partial |
| `updateDraft` | Edit-details dialog on a draft requisition |
| `setTerms`, `addDeliverySchedule`, `amend`, `recordConfirmation` | Purchase-order dialogs; the History tab's three tables could previously only ever be empty |
| `list` / `getById` (inspections) | New Recorded-inspections tab and `quality-inspections/:id` detail page |
| `setDisposition` | Row action on rejected inspection lines |
| kit `create` / `addComponent` / `removeComponent` | Logical-kits tab beside the procedure templates |
| `suggest` (picking) | Preview drawer, including the batches passed over and why |
| `getPutawaySuggestion` | Drawer on a warehouse's locations card (service method written from scratch) |
| `setPreference` (theme) | Three-state menu; "follow system" had been unreachable after the first click |

Three defective call sites went with them: a rejection that sent a null note (so the approval-note
banner could never populate), an award that sent a null rationale, and a dismissal driven by
`window.prompt` — unstyleable, laid out left-to-right under Arabic, and silently suppressible.

### 2. Route guards were incomplete

An earlier pass added `permissionGuard` to 52 routes. **It missed 21**, including
`requisitions/:id`. The nav hid those links, so the hole was only reachable by typing a URL — but
that made the hidden link a suggestion rather than a rule. All routes are now guarded, and every
route's permission code matches its nav entry's, checked mechanically.

A `**` fallback route was also added. Without one, a wrong address rendered nothing, which is
indistinguishable from a screen that failed to load.

### 3. The migrations now have a real database under them

Outstanding since the PDF flagged it in August. **All 175 migrations applied cleanly to PostgreSQL
18.6**, producing 76 inventory tables across per-module schemas (hr 165, inventory 76, emr 73,
billing 49, pharmacy 35, workflow 16, shared 12).

### 4. The concurrency lock is no longer an unverified assertion

`InventoryConcurrencyLock` uses `pg_advisory_xact_lock`, which SQLite cannot execute, so
`NoOpInventoryConcurrencyLock` was injected into the one shared fixture that **398 test files** use.
Every inventory test ran with serialization off, and every *"Lock first, then read: reversing these
two lines is exactly the double-allocation bug"* comment was an assertion nothing checked.

`ReservationConcurrencyTests` now checks it against a real Postgres, on independent connections,
inside real transactions — the shape `TransactionBehavior` produces in production, which handler
tests otherwise never exercise because they call handlers directly and so have no ambient
transaction at all. A transaction-scoped advisory lock taken outside a transaction is released
immediately and protects nothing.

**The tests were verified to detect the thing they claim to**: swapping the no-op lock back in makes
the eight-caller test fail with over-allocation. Worth recording that the *two*-caller version does
**not** fail without the lock — two callers usually serialise by luck. That one documents the
contract; the eight-caller one is the detector.

Also fixed: `ExpireStaleReservationsCommandHandler` took advisory locks in a `foreach` over an
unordered result and held each to transaction end, so two concurrent sweeps could acquire in
opposite order and deadlock. Now ordered by `(ItemId, WarehouseId)` — a single global lock order.

---

## Corrections to the approved plan

**The plan said to replace the SQLite fixture with Postgres.** That fixture is used by 398 test
files across Billing, Auth, EMR, HR and Pharmacy — not just inventory. Making all 2,000-odd tests
pay for a real database to benefit about a dozen is a bad trade, and it would put seven other modules
at risk on an inventory-scoped branch. `PostgresFixture` was **added alongside** instead, used only
where the question is specifically about behaviour SQLite gets wrong. `[RequiresPostgresFact]` skips
rather than fails when no server is reachable, so the suite still runs on a machine with no database.

**The plan called the query-shape problem "~20 inventory handlers".** It is 22 in inventory and
**106 files across the whole codebase**. The inventory subset is in scope; the rest is not, and
should be logged for the other modules rather than silently inherited.

**The claim those workarounds rest on was tested rather than assumed.** SQLite genuinely cannot
translate `DateTimeOffset` in `WHERE` (`InvalidOperationException: could not be translated`) or in
`ORDER BY` (`NotSupportedException`). `SqliteDateTimeOffsetProbeTests` pins both, so if EF Core ever
gains the translation the workarounds can be deleted on a failing test rather than by guesswork.

---

## Still open

- **The 22 materialise-before-filter handlers.** Now unblocked — `PostgresFixture` exists, so the
  affected handlers can be moved to server-side filtering with Postgres-backed tests. `GET
  /inventory/analytics/kpis` and all three dashboard tiles still read the whole
  `InventoryTransactions` table on every call, which is the first screen every user opens.
- **`GetIssuesListQueryHandler` has no server-side `Take`** — you cannot page what you cannot order,
  and it cannot order on `DateTimeOffset` under SQLite.
- **No screenshot evidence, and no end-to-end walk** of requisition → PO → receipt → inspection →
  issue against the live database. Everything above is verified by compilers and tests, which is the
  standard that let a returns list ship a 500-on-every-request.
- **54 queries with no test references**, notably the reference-data list queries the whole UI
  depends on.
- **Three supplier-scorecard endpoints, two DTOs, two calculation paths.** Pick one.
- **`POST /inventory/patient-consumption` bypasses MediatR**, skipping permission, validation and
  audit behaviours.
- **`GenericRepository.GetByIdAsync`/`Update` tracking bug** — now provable against a real database.

## Environment notes

See `docs/backend/Inventory/TESTING-WITH-POSTGRES.md` for setup, including two leftover settings on
a fresh machine (`NUGET_PACKAGES` pointing at a non-existent drive; a missing Visual Studio NuGet
fallback folder) and the misleading Jest `preset not found` error that is really a missing VC++
runtime.
