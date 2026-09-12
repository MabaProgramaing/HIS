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

### 5. The queries the dashboard runs no longer read the whole ledger

Five handlers filtered in memory what the database could have filtered. Four of them are the
analytics and dashboard screens — the first thing every user opens.

| Handler | Was | Now |
|---|---|---|
| `GetInventoryKpis` | The **entire** `InventoryTransactions` table, every call | Period in the `WHERE` clause |
| `GetTopConsumedItems` | Every `Issue` transaction ever recorded | Filtered and `GROUP BY` in SQL |
| `GetConsumptionTrend` | Same, then bucketed by month in memory | One row per month from SQL |
| `GetStockMovementByWarehouse` | Every transaction in every active warehouse | One row per warehouse from SQL |
| `GetIssuesList` | Three joins across all issue history, paged in memory | `WHERE` plus a server-side `LIMIT` |

`InventoryTransaction.InboundTypes` became a public array so a query can use it — `Contains` renders
as `IN (...)`, whereas the equivalent call to `IsInbound` cannot be translated and was itself forcing
rows into memory.

`PostgresFixture` builds the schema once per run and clones it with `CREATE DATABASE ... TEMPLATE`.
`EnsureCreated` over this model builds 400-odd tables and takes about fifteen seconds; paying that
per test would have made the approach unaffordable past a handful.

**The cost, stated plainly:** those tests skip on a machine with no PostgreSQL, and the suite went
from 21m11s to 26m45s. CI has to provide a server rather than rely on the skip.

### 6. The system was actually run, for the first time

Everything above this point was verified by compilers and tests. This is the part that was not.

PostgreSQL 18.6 and Memurai (Redis-compatible, since Redis has no current Windows build) were
installed locally, the API started against them on `:5080`, the identity seeder ran, and admin
logged in. `/health/live` reports Healthy; `/health/ready` reports Degraded, which is correct on a
fresh instance — the workflow heartbeats report "never ticked yet" rather than fabricating a healthy
answer, exactly as their comments say they should.

**Redis is a hard startup dependency, not a soft one.** `ConnectionMultiplexer.Connect` is resolved
eagerly in `AddInfrastructure`, so with no Redis the API dies during seeding — after writing roles
and the bootstrap admin. For something used as a cache, that is worth knowing before a deployment
discovers it.

Every endpoint behind today's work answered with real seeded data:

| Endpoint | Result |
|---|---|
| `analytics/kpis` | 200 — turnover 0.16x, days of stock 2339.2, availability 72.73% |
| `dashboard/consumption-trend`, `top-consumed-items`, `stock-movement-by-warehouse` | 200 |
| `ledger/issues` | 200 |
| `returns` | 200 — the list that used to 500 on every request |
| `quality-inspections` | 200 |
| `classification/abc-analysis` | 200 — 1 item analysed, class A, value 290 |
| `supplier-scorecards` | 200 — 3 rated, 1 unrated |
| `warehouses/{id}/locations/putaway-suggestion` | 200 — proposes COLD-F1 (vaccine fridge) |
| `picking-policies/suggest` | 200 — FEFO, 90-day shelf-life floor |
| `replenishment/suggestions`, `logical-kits`, `purchase-orders` | 200, all with seeded rows |

The last four matter most: they are the endpoints behind screens built today, including two client
methods written from scratch. They return data, so those screens have something to show.

### 7. The screens were walked, and photographed (2026-09-07)

`frontend/tools/ui-walk.mjs` and `ui-walk-interactions.mjs` drive Chromium against the running dev
server. A screen counts as clean only if the browser reported no console error, no uncaught
exception, and no 4xx/5xx from the API — a screenshot alone would only prove something was painted.
Output is in `docs/reports/screenshots/2026-09-07/`.

**14 top-level screens, all clean.** Dashboard, items, requisitions, purchase orders, quality
inspections, replenishment, procedure templates, picking policies, warehouses, returns, analytics,
classification, supplier scorecards, and a deliberately wrong URL.

**8 interactions, all working** — the parts added on 2026-09-06 that a page load never reaches: the
Recorded-inspections tab, the Logical-kits tab, the picking preview drawer, the putaway drawer, the
replenishment Suggestions tab, purchase-order and requisition detail pages, and the Arabic switch.

Worth singling out:

- The **dashboard renders all three charts I rewrote** — Top Consumed Items, Consumption Trend and
  Stock Movement by Warehouse — populated from the server-side-grouped queries, alongside 22 active
  items, 115 shortages and the expiring-lots banner. That is the query rewrite proven end to end.
- The **`**` fallback route** shows the not-found page inside the module frame, with the nav intact.
- **Arabic mirrors correctly**: nav on the right, charts flipped, every string translated. This is
  where a missing or mis-encoded catalogue entry would have shown, and none did — including the
  Arabic added yesterday, which had to be repaired once for double-encoding.

**One defect found, and it is pre-existing.** Required-field asterisks render on their own line
below the label rather than beside it (visible in `22-picking-preview.png`). `.inventory-field` is a
flex column, and the markup `{{ label }} <span aria-hidden="true">*</span>` makes the text and the
span two separate flex items, so each gets its own row. It affects **18 files**, the oldest dating to
2026-08-30, so it long predates this work — the screens built yesterday inherited it by following the
established pattern. The fix is markup rather than CSS (the label text and the asterisk need a
wrapping element), which is why it is reported rather than changed at the end of a long session.

This is what the walk was for: nothing in the compiler, the tests or the API responses would have
surfaced it.

---

## Still open

- **The remaining materialise-before-filter handlers.** ABC classification and the supplier
  scorecard are in progress; the rest are lower-traffic. Note the pattern exists in **106 files
  codebase-wide** — the other modules inherit the same problem and it should be logged for them
  rather than fixed silently here. *Closed for inventory 2026-09-12 (HIS-036): 19 handlers now group,
  sum, bucket or pick in SQL (expiring stock, shortages, overview, valuation, movement analysis, KPIs,
  ABC, spec reports, matching worklist, planner, availability, cold chain, quotations); the one fold left
  is the supplier scorecard's per-supplier on-time arithmetic over receipts already filtered to the
  period. Other modules, same heuristic count: Billing 25, EMR 21, HR 27, Pharmacy 7 — logged, not touched.*
- **Required-field asterisks sit on their own line** in all 18 files using that markup — see
  section 7. Pre-existing, cosmetic, and a markup fix rather than a CSS one. *Closed 2026-09-10 (585924a0) by the
  `.inventory-field` wrapping-row rule, with measured screenshots; HIS-037 added `required-marker.spec.ts`, which
  holds every marker inside that label class and the rule in place.*
- **No transactional walk.** Section 7 covers every screen and the controls added yesterday, but
  read-only: nobody has driven requisition → PO → receipt → inspection → issue *through* the screens
  and watched the stock move. The screens load and the dialogs open; that a full document lifecycle
  completes through the UI is still unproven.
- **54 queries with no test references**, notably the reference-data list queries the whole UI
  depends on.
- **Three supplier-scorecard endpoints, two DTOs, two calculation paths.** Pick one. *Closed 2026-09-12
  (HIS-035): the period query survives; the other two routes answer 410 — `docs/backend/Inventory/SUPPLIER-SCORECARD.md`.*
- **`POST /inventory/patient-consumption` bypasses MediatR**, skipping permission, validation and
  audit behaviours. *Closed 2026-09-12 (HIS-034): the endpoint sends `RecordClinicalConsumptionCommand`;
  the adapter sends the same command. The inner commands were already gated and audited -- what the
  endpoint lacked was message-level validation and the pipeline around it.*
- **`GenericRepository.GetByIdAsync`/`Update` tracking bug** — now provable against a real database.

## Environment notes

See `docs/backend/Inventory/TESTING-WITH-POSTGRES.md` for setup, including two leftover settings on
a fresh machine (`NUGET_PACKAGES` pointing at a non-existent drive; a missing Visual Studio NuGet
fallback folder) and the misleading Jest `preset not found` error that is really a missing VC++
runtime.
