# Inventory module — state, features, gaps and flags

**Date:** 2026-09-03, revised 2026-09-05
**Branch:** `inventory` (541 commits ahead of `main`, never merged — see [Branch divergence](#branch-divergence))
**Scope of this report:** the GreenLand HIS inventory module, backend and frontend.

---

## 1. Where the module stands

The inventory module is feature-complete against the requirements document and is deployed at
`greenland.mabahosting.com/inventory`. It covers 43 feature areas across 77 routes and 72 pages.

What is *not* finished is the interface. A UI/UX redesign is in progress: three shared page
templates now exist, all 16 record screens are migrated onto them, along with 17 of 23 list screens
and 7 of 8 form screens.
The remaining work is mechanical rather than exploratory — the patterns are
settled and proven. Dialogs are the largest untouched item.

| Area | State |
|---|---|
| Backend feature coverage | Complete against the requirements doc, including four spec-gap phases |
| Backend §43 scenario coverage | Complete (four scenarios) |
| Frontend feature coverage | Complete — every backend capability has a screen. (Was not true when written: 18 capabilities had no UI. Closed 2026-09-06, see [the reachability report](2026-09-06-inventory-reachability-and-postgres.md).) |
| Frontend UI/UX redesign | In progress — detail pages done, lists and dialogs outstanding |
| Deployed | Yes |
| Merged to `main` | **No** — deliberate, see [Branch divergence](#branch-divergence) |

---

## 2. Built features

### 2.1 Backend

Beyond the original module, four spec-gap phases were closed (logged in
`docs/backend/Inventory/2026-08-29-spec-gap-closure.md`):

**Costing and valuation (§25).** `InventoryTransaction` previously carried no cost at all, and the
valuation report described itself as *"an approximation, not true costing"* — it valued all stock at
the most recent receipt price, so a purchase at a new price silently revalued history. Now:
`InventoryTransaction` carries `UnitCost` / `TotalCost` / `CostMethod`, stamped once and never
recalculated; `ItemCostState` maintains a running weighted average **per item and warehouse** (the
same item bought under two contracts for two facilities genuinely has two costs); internal transfers
preserve cost, so moving stock creates no purchase cost. New permission `inventory:cost:view` —
seeing how much stock exists and seeing what it is worth are different rights.

**Supplier contracts and pricing (§27).** Contract headers and lines, volume breaks, effective
dating, and supersession — a superseded price stays listed so an order raised under it can still be
explained.

**Replenishment planning (§19).** Reorder points, target quantities and suggested orders.

**Events, reports, stock count and the negative-stock guard (§36, §38, §23, §34).** Domain event
catalog for finance and downstream consumers, report endpoints, and the guard that prevents a
movement driving a balance below zero.

**§43 end-to-end scenario coverage.** Four full scenarios verified against the running system,
documented in `docs/backend/Inventory/2026-08-30-scenario-coverage-plan.md`.

### 2.2 Frontend feature areas

43 areas, all with working screens:

*Master data* — items, item master data, manufacturers, suppliers, warehouses, classification,
barcodes, procedures (templates and versions).

*Procurement* — requisitions, RFQs and quotation comparison, purchase orders with full lifecycle,
supplier contracts, supplier scorecards, invoice matching.

*Receiving and quality* — goods receipts with batch capture and discrepancy resolution, quality
inspections, supplier returns.

*Stock movement* — issues, returns, warehouse transfers, department requisitions, stock transfers,
pick lists, distribution.

*Stock control* — adjustments, cycle counts, reservations, consignment, disposals.

*Monitoring* — dashboard, stock overview, expiring stock, cold chain, warehouse shortages, recalls,
traceability, audit log, ledger.

*Analysis* — analytics, stock valuation, item movement analysis, replenishment, spec reports,
integration.

### 2.3 Shared UI foundations built during the redesign

| Component | What it owns |
|---|---|
| `inventory-page.component` | Page frame, `bare` escape hatch, skip link, density toggle |
| `inventory-list-page.component` | Filter slot, KPI slot, result bar with active-filter chips, inline error + retry, table card, cursor load-more |
| `inventory-detail-page.component` | Back link, title, status slot, actions slot, fact strip, banner slot |
| `inventory-form-page.component` | Head, body, **sticky footer** with fixed button order and inline save errors |
| `record-actions` (model + renderer) | One primary computed from status, ≤1 outlined secondary, rest in an overflow with destructive last |
| `inventory-drawer.component` | RTL-aware drawer; `busy` blocks dismissal |
| `inventory-row-actions.component` | Row kebab, `appendTo="body"` |
| `clickable-row.directive` | Whole-row activation with inner-control guard |
| `density.service` | Table density preference |
| `InventoryAlertsService` | Lazily-cached shortage and expiry counts |

Design tokens (`--gl-*`) cover spacing, type scale, weights, line heights, radii, shadows, status
triads (fg/bg/border), motion, focus and z-index.

---

## 3. Redesign progress

Page stylesheets are the burndown metric — every page styling itself is precisely why nothing looked
like one system.

**5,666 → 4,301 lines** across 67 files (−24%).

| Archetype | Converted | Total |
|---|---|---|
| Detail pages | **16** | 16 |
| List pages | **17** | 23 |
| Form pages | **7** | 8 |
| Dialogs on the shared form dialog | 5 | 46 |
| Pages using the computed action model | 9 | — |

Every record screen now answers the same questions in the same order — what is this, is it alright,
what do I do next, what is inside it — and puts its actions in the same place.

---

## 4. Bugs found and fixed

These were found while migrating screens. None would have been caught by a build, a lint or a test
run; each needed someone to read the markup or look at the rendered page.

### 4.1 The purchase-order lifecycle was invisible on screen — **functional**

The card holding open quantity, **Send**, **Close**, delivery schedules, amendments and supplier
confirmations was nested inside `<div class="print-only">`, which is `display: none` except when
printing. Its own `no-print` class then hid it from the printout too.

**Consequence:** an Approved order could not be sent and a received one could not be closed from
that page at all. Six pieces of functionality were unreachable.

Fixed by moving the content into on-screen tabs. Audited all other `print-only` blocks — the rest
correctly contain only a `gl-printable-document`.

### 4.2 Six lists presented a loaded page as a total — **information**

Inventory APIs paged by cursor and returned `{items, nextCursor, hasMore}` with **no `totalCount`**.
Every KPI computed as `rows().length` therefore counted the ~20 rows on screen while the label
claimed otherwise.

Worst case: the recall page's *"Quantity blocked"* and *"Batches affected"* summed quantities across
one page, so a partial figure read as the facility's total exposure to a recall.

Fixed in two steps. First the labels were made honest — `(loaded)`, tiles filtering to the rows they
count, and the two single-tile "Total" grids deleted rather than relabelled. Then the API was taught
to count (§7.3), so the tiles now carry real totals and the hedge came off everywhere except the two
recall figures that are sums rather than counts.

### 4.3 The returns list returned 500 on every request — **functional, production**

Every call to `/api/v1/inventory/returns` failed, including the three status-filtered calls the KPI
tiles make per page load. The cause was `OrderByDescending(r => r.Id)` applied to the *projected*
query: `ReturnTransactionDto` is a positional record, so EF could not reduce that lambda to a column
and tried to sort by the whole constructor call across two joins — untranslatable on any provider.

The handler now filters, counts, orders and pages on the entity set and projects once the row set is
settled, which also runs the joins over one page rather than the whole table. Recalls, disposals and
consignment already did it this way; returns was the outlier.

**Why nothing caught it:** the list query had no test coverage at all. Two tests now cover it and
reproduce the original failure against the existing SQLite fixture.

### 4.4 A voided warehouse transfer rendered green

`severity` was a literal on the tag rather than a function of status.

### 4.5 Dashboard chart layout rules did not exist

`.dashboard__charts-grid` and `.dashboard__chart-split` were referenced by the template and styled
nowhere, so cards meant to sit side by side stacked full-width and the split card ran to twice its
intended height.

### 4.6 Accessibility

- Consignment add-a-line form: every control had a placeholder and **no label**, so the moment
  someone typed, the only indication of what the field was disappeared — and a screen reader never
  had one.
- Cycle-count quantity inputs had no accessible name.
- Supplier-contract and dashboard labels were uppercased. This is an **i18n correctness** issue, not
  taste: Arabic has no case, so the distinction uppercase was carrying vanishes entirely in the RTL
  locale.

---

## 5. Lighthouse audit — 2026-09-03

Run against the deployed dashboard (`/inventory/dashboard`, desktop, Lighthouse 13.4.1).

| Category | Score |
|---|---|
| Performance | 74 |
| Accessibility | 92 |
| Best practices | 81 |
| SEO | 82 |

Metrics: FCP 1.5 s · LCP 2.5 s · Speed Index 2.5 s · TBT 10 ms · **CLS 0.096** · server response
300 ms · first-party JS+CSS 309 KB.

### Fixed in this branch

| Finding | Cause | Fix |
|---|---|---|
| CLS 0.096 | The 18rem plot height existed only on the branch that rendered a chart, so cards grew when data arrived | Reserved the box across loading, empty and loaded states — removes effectively all measured shift |
| Contrast 3.65 / 4.09 on triage alert cues | `opacity: 0.75` blended the status foreground into its own tinted background | Dim by weight instead. Now measures **5.30 / 4.51 / 7.15** for danger / warning / info (AA needs 4.5) |
| No meta description | — | Added |
| Tab title was `his-inventory` | Angular scaffold default | Now `Inventory — GreenLand HIS`. Staff run several modules side by side and pick tabs by title |
| Charts stacked instead of pairing | Grid rules never written | Added |

### Not fixed — out of scope or not ours

- **8 failing contrast labels** (`OVERVIEW`, `MASTER DATA`, `PROCUREMENT` …) at 3.59 — these are
  `gl-module-nav` section titles in `his-shared`, consumed by all 8 apps. See §7. *Closed 2026-09-12
  (HIS-037): the 0.8 opacity is gone; light 5.28:1 on the module sidebar, dark 7.06:1, shell chrome 6.66:1.*
- **Unnamed `role="alertdialog"`** — the `gl-confirm-dialog` outlet sits in the DOM with no header
  until a confirm is raised. Genuine (a screen reader sees a nameless dialog), but the fix is in
  `his-shared`. See §7. *Closed 2026-09-12 (HIS-037): the outlet is `aria-hidden` until a confirmation opens;
  the open dialog is named by its header (`aria-labelledby`), asserted in `confirm-dialog.component.spec.ts`.*
- **Most performance and best-practices penalties are Chrome extensions in the auditing profile**,
  not this app: 1.7 MB of unused JS from one `chrome-extension://` content script, the deprecated
  `unload` handler, and the bfcache block are all extension origins. A clean-profile re-run would
  score materially higher.
- **`robots.txt` invalid** (13 syntax errors) — served by the host, not in this repository.
- **4-hour cache lifetime** on hashed JS/CSS bundles — a hosting/CDN header setting. Angular emits
  content-hashed filenames, so these can safely be cached for a year.

---

## 6. Gaps — redesign work outstanding

| # | Work | Size |
|---|---|---|
| 1 | Apply the dialog decision rule across the remaining **41 dialogs** | Largest remaining item |
| 2 | Migrate the last form page (`item-form`, 584 lines) | Small |
| 3 | Give the six non-archetype "list" pages the primitives, not the template | Small |
| 4 | Restructure inventory's nav *data* (45 links in 8 sections) and extend badges | Small |
| 5 | Give the 26 non-archetype pages tokens and card primitives only | Small |

**Dialog widths are unmanaged.** 41 of 46 dialogs remain across **ten different widths** — 34rem (×10), 30rem
(×10), 28rem (×9), 32rem (×8), 26rem (×3), 24rem (×2), and one each at 36/46/56/60rem. Nobody
decided this. Target: two widths, 32rem and 60rem.

~~**18 list pages still report load failures through a toast.**~~ **Closed.** Three remain and all
three are deliberate: a pick-list detail load (which must not blank the worklist behind it), the
goods-receipt print preview, and the inspection form. Every list load failure now replaces the table
with a retry.

~~**Three list pages have no loading state at all.**~~ **Closed.** Suppliers and warehouses had no
error handler either, so a failed load left stale rows on screen with nothing marking them stale.

**204 `pInputText` occurrences** should be swept for the placeholder-as-label pattern found in
consignment.

---

## 7. Flagged — needs a decision from you

### 7.1 Branch divergence

`inventory` is **541 commits ahead of `main`** and has never been merged, per your instruction
("Never merge — inventory only"). The plan respects this, but the cost is real and worth restating:

- `gl-form-dialog` and a newer palette live on `origin/main`. 46 dialogs would have used them;
  instead an inventory-owned dialog is being built. **The duplication is deliberate, not an
  oversight.**
- The two branches keep diverging with every commit. The longer this runs, the more expensive an
  eventual reconciliation becomes.

### 7.1b Visual re-skin — **done 2026-09-05**

Four screens generated by Stitch from the design brief drove a token-level re-skin. The finding that
shaped it: Stitch used all twenty brief tokens verbatim, so the work was closing the gap between the
tokens as specified and as rendered, not adopting a new palette. Colours were left alone.

Changed: radius tightened to 4–6px, a faint tint under the sticky table header, one control height
across buttons/inputs/selects, the three print-only hardcoded hex values replaced with tokens, and
the dashboard triage lane turned into a grid so three alerts no longer eat three rows above the fold.

**Dark mode now has a switch.** It had 28 tokens and PrimeNG's `darkModeSelector` already wired with
nothing setting the attribute. `ThemeService` mirrors `DensityService`; three states, defaulting to
system. Measuring caught a real defect: the brand teal `#0f766e` reaches only 2.85–3.37 on dark
surfaces against the 4.5 a link needs, so dark mode lifts the primary to teal-400 (8.38 worst case)
and flips the button label to the canvas colour.

Scoped to inventory via a single `:root` block in `his-inventory/src/styles.scss`. Verified by
rebuilding `his-hr` and confirming its stylesheet is byte-identical — same hash, same filename.

Not copied from Stitch: the Inter font (no Arabic coverage), uppercase sidebar labels (forbidden by
the brief, and the subject of §7.2), and 52 unused Material-scale colours.

### 7.2 Accessibility fixes blocked by shared code

Two Lighthouse failures are in `his-shared`, consumed by all 8 apps (`his-hr`, `his-emr`,
`his-pharmacy`, `his-billing`, `his-lab`, `his-workflow`, `his-shell`):

1. **8 nav section labels at 3.59 contrast** (`#7f8988` on white at 8.4pt). Below the 4.5 AA
   threshold. Affects every app, not just inventory.
2. **Confirm-dialog outlet has no accessible name.**

Both are small fixes. Both are outside the scope you set. **Say the word and I will do them** — they
would lift accessibility from 92 toward 100 across the whole platform, not just this module.

**Attempted 2026-09-05, blocked as expected.** The rule is
`module-nav.component.scss:136` — `text-transform: uppercase` plus `letter-spacing: 0.08em` and
`opacity: 0.8`, and it is the opacity on a muted foreground that produces the 3.59. The component is
view-encapsulated, so inventory cannot override it from its own global stylesheet without
`::ng-deep`, which would be a worse fix than editing the one line. Three lines in one shared file
would resolve it for all eight apps.

### 7.3 ~~The API cannot answer "how many are there?"~~ — **resolved 2026-09-03**

`CursorPagedResult` now carries an optional `TotalCount`, counted over the filters but before the
cursor narrows the query. **16 inventory list endpoints report a real total.**

Two deliberately do not, and the parameter is optional so that "we do not count this" stays sayable:

- **The stock ledger** is append-only and grows with every movement. Its screen is a scrolling audit
  trail where nothing claims a total, so a full scan is a cost nobody asked for.
- **The issues list** applies its date filters after materializing, so a SQL count would include rows
  the filter later removes. A wrong total is worse than none.

The result bar now distinguishes three states in words: *"20 of 143"* while paging through a known
total, *"12 results"* once everything matching is loaded, *"20 loaded"* where the endpoint does not
count. `createStatusTotals` carries the per-status KPI pattern.

**Still open — one genuine gap.** The recall page's *"Quantity blocked"* and *"Batches affected"* are
**sums, not counts**. A count of recalls is not a sum of the stock they blocked, so those two keep
the `(loaded)` label. Answering them properly needs a summary endpoint of the kind
`warehouse-shortages` already has. On a recall screen this is not a cosmetic distinction, so it is
worth doing when there is appetite.

Numbered pagination is now possible where a total is reported, though lists remain load-more by
choice — that is a design decision rather than a constraint.

### 7.4 Hosting configuration

- `robots.txt` has 13 syntax errors.
- Static bundle cache lifetime is 4 hours; Angular content-hashes filenames, so a year is safe and
  would remove a repeat visitor's re-download entirely.

Neither is in this repository.

---

## 8. How this was verified

Every batch: `nx lint his-inventory` → `nx test his-inventory` → `nx build his-inventory`, all
green, 49 frontend tests and 735 inventory backend tests passing. Compiled output was checked
rather than build exit codes — Angular scopes
component styles with `[_ngcontent-*]` and compiles them into JS chunks, so plain CSS greps mislead,
and rules that lose on specificity to PrimeNG compile perfectly.

An orphan audit ran after each stylesheet trim, checking that no class still used in a template had
lost its rule. The i18n parity spec (exact en/ar key parity) stayed green throughout.

**Honest limit:** build, lint, tests and the Lighthouse numbers are verifiable from here.
*"Beautiful"* is not. The three template pilots and the dashboard are the ones worth looking at
before the pattern is applied to what is left.

**Verification is not possible on every machine.** This report was last revised from a checkout with
no Node or .NET runtime installed, so nothing in it was re-verified at that point -- the numbers come
from reading the tree, and the green build/lint/test claims above refer to the commits that made
them.
