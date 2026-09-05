# GreenLand HIS — Inventory module UI design brief

**For:** Google Stitch (or any tool/designer producing screen designs)
**Date:** 2026-09-05
**Product:** GreenLand Hospital Information System — Inventory module
**Platform:** Web, desktop-first (1280–1920px), responsive down to tablet. Not a mobile app.

---

## 1. What this system is

Hospital inventory management. It tracks physical medical stock — drugs, consumables, devices —
from purchase order through receiving, storage, movement between warehouses, issue to departments
and patients, and finally to disposal or return.

**Who uses it, all day, on a desktop:**

| Role | What they do here |
|---|---|
| Storekeeper / warehouse clerk | Receives deliveries, counts stock, moves it between locations |
| Purchasing officer | Raises requisitions and orders, compares supplier quotes, chases deliveries |
| Pharmacist / stock controller | Watches expiry, shortages, cold chain, recalls |
| Quality inspector | Inspects received goods, quarantines, returns to supplier |
| Department nurse | Requests stock from central stores |
| Finance / auditor | Reads valuation, ledger, audit trail |

**This is not a consumer product.** People use it for hours, repeatedly, often standing at a
receiving bay with a paper delivery note in one hand. Speed of scanning and confidence in what the
numbers mean matter far more than delight.

### Two hard constraints

**Bilingual, English and Arabic, with full RTL.** The entire layout mirrors. Arabic has **no upper
case**, so *never* use `text-transform: uppercase` or letter-spacing to distinguish a label from a
value — that distinction vanishes in Arabic. Use size, weight and colour instead. Every label,
heading and button is translated; assume Arabic strings run **20–40% longer** than English and
design so nothing clips or wraps badly.

**Clinical safety.** A wrong or ambiguous number here has consequences: a missed expiry date, a
recalled batch already given to a patient, a stockout of something a theatre needs. Ambiguity is a
defect, not a style choice.

---

## 2. The design principle to hold on to

> **The interface should have almost no contrast of its own, so the only thing that pops is a
> status that needs a person.**

Everything structural is quiet: white cards on a soft grey canvas, hairline borders, one accent
colour used only for interactive things. Saturated colour is reserved for *state that changes what
someone does today* — an expiring lot, a rejected disposal, a discrepancy blocking inspection.

Concretely, this means:

- **Cards get a border, not a shadow.** A page with KPIs, filters and a table would otherwise be a
  dozen floating rectangles. Shadow is reserved for things that genuinely float: dialogs, drawers,
  sticky footers, popovers.
- **Lifecycle states are neutral grey.** Draft, Submitted, Approved, Closed are *where a record
  sits*, not a problem. Only genuine attention states get colour. If everything is a coloured tag,
  a genuinely expiring lot has no way to stand out.
- **Table rows: hairline separators and a hover tint. No zebra striping.** Striping doubles the
  page texture and competes with status colour.
- **Three gaps carry ~95% of the layout:** 2rem between major sections, 1rem within a section,
  0.5rem between adjacent controls.

---

## 3. Design tokens — use these exact values

These are the live tokens. Please build the design system on them rather than inventing a palette.

### Colour

```
Brand / interactive
  primary            #0f766e   (teal — interactive only, never decorative)
  primary-hover      #0b5c56
  primary-active     #094e49
  primary-light      #ccfbf1
  primary-soft       #f0fbfa

Surfaces
  bg (cards)         #ffffff
  canvas (page)      #f4f6fa
  surface            #f8fafc
  surface-hover      #f1f5f4
  border             #e2e8e7
  border-strong      #cbd5d4

Text
  text               #10201e
  text-muted         #5f6b6a
  text-subtle        #8a9594
  text-on-primary    #ffffff

Sidebar chrome (deliberately near-black, never theme-swapped)
  chrome-bg          #0d1b19
  chrome-text        #e8f3f1
  chrome-text-muted  #8fa39f
  chrome-border      #1a2e2b
  chrome-active      #14332f
  chrome-hover       #132420
```

**Status triads.** Every status needs three values — text, tint, border — never one:

| Status | Foreground | Background | Border |
|---|---|---|---|
| Success | `#15803d` | `#def7ec` | `#a7e3c4` |
| Warning | `#b45309` | `#fef3c7` | `#f5d78e` |
| Danger | `#b91c1c` | `#fee2e2` | `#f5b5b5` |
| Info | `#1e40af` | `#dbeafe` | `#b3cdf7` |
| Neutral | `#64748b` | `#f8fafc` | `#e2e8f0` |

> **Contrast rule, learned the hard way:** all five foreground/background pairs pass WCAG AA at full
> strength (danger 5.30, warning 4.51, info 7.15). Do **not** apply opacity to status text to make
> it "quieter" — that blends the foreground into its own tint and drops it below 4.5. Dim with
> weight or size instead.

### Typography

Font stack: `'Segoe UI Variable Text', -apple-system, 'Segoe UI', Roboto, Tahoma, sans-serif`
(Tahoma is what renders Arabic cleanly — keep it in the stack).

| Token | Size | Used for |
|---|---|---|
| xs | 0.75rem / 12px | Fact labels, table column headers, tab counts |
| sm | 0.875rem / 14px | Secondary text, hints, filter chips |
| base | 0.9375rem / 15px | Body, table cells, section titles |
| lg | 1.0625rem / 17px | — |
| xl | 1.375rem / 22px | Page `h1` |
| 2xl | 1.875rem / 30px | Reserved (too loud for a data screen) |

Weights: 400 / 500 / 600 / 700. Line heights: tight 1.15, snug 1.35, base 1.5.
Tracking: tight −0.01em on headings.

**Section titles are body size, weight 600, sentence case.** Not smaller, not uppercase, not grey.
They were previously styled smaller and lighter than the content beneath them, which is why pages
read as one flat wall.

### Spacing, radius, shadow, motion

```
Spacing (4px base)   4 · 8 · 12 · 16 · 20 · 24 · 32 · 40 · 48 px
Radius               sm 6px · base 8px · lg 14px · xl 20px · full 999px
Shadow (float only)  card:  0 1px 2px rgb(15 23 42 / .04), 0 2px 8px rgb(15 23 42 / .05)
                     hover: 0 2px 4px rgb(15 23 42 / .06), 0 8px 24px rgb(15 23 42 / .09)
Motion               fast 120ms · base 200ms · ease cubic-bezier(0.2, 0, 0.2, 1)
Focus ring           2px solid #0d9488, 2px offset  (on dark sidebar: #5eead4)
```

**Table density is a user setting.** Comfortable = 12px cell padding; compact = 6px vertical, 10px
horizontal. Compact keeps the same font size — someone triaging a shortage list wants *more rows*,
not smaller text, because shrinking type costs legibility on drug names.

---

## 4. Application shell

```
┌────────────────────────────────────────────────────────────────────────┐
│ ▓ Sidebar   │  Header: module title · search · density · lang · user   │
│ ▓ near-black├──────────────────────────────────────────────────────────┤
│ ▓ #0d1b19   │                                                          │
│ ▓           │   Page content, max-width 120rem, centred                │
│ ▓ 8 groups  │   on canvas #f4f6fa                                      │
│ ▓ 45 links  │                                                          │
└────────────────────────────────────────────────────────────────────────┘
```

The sidebar is a fixed dark "chrome" element, the way most admin shells work. It does not swap with
the light/dark theme.

### Navigation — 8 groups, 45 links (the real structure)

| Group | Links |
|---|---|
| **Overview** | Dashboard · Stock overview |
| **Master data** | Items · Categories & UoM · Barcodes · Warehouses · Suppliers · Supplier scorecards · Manufacturers · Procedure templates |
| **Procurement** | Requisitions · RFQs · Supplier contracts · Purchase orders · Invoice matching |
| **Receiving & quality** | Goods receipts · Quality inspections · Quarantine · Supplier returns |
| **Stock movement** | Issues · Department requisitions · Picking · Picking policies · Stock transfers · Warehouse transfers · Reservations |
| **Stock control** | Cycle counts · Adjustments · Returns · Disposals · Recalls · Consignment · Replenishment |
| **Monitoring** | Warehouse shortages · Expiring stock · Cold chain · Stock valuation · Spec reports · Ledger |
| **Analysis** | Analytics · Classification · Consumption report · Trace explorer · Activity log · Integration |

**Known problem worth solving in the redesign:** 45 links in 8 groups is at the limit of what a
sidebar can carry, and a further ~30 screens live behind tabs inside hub pages where the nav cannot
surface them at all. Only 2 of the 45 links currently carry a badge (shortages, expiring stock) —
badges are the most valuable signal in this nav and are barely used.

---

## 5. The four page archetypes

72 pages. 47 fall into three archetypes; the rest are bespoke dashboards, reports and hub pages.
**Design the archetypes well and most of the module is done.**

### 5.1 List page — 23 pages

```
┌ Title + subtitle ───────────────────────── [density] [＋ Primary action] ┐
│                                                                          │
│ [ 🔍 search        ] [ status ▾ ] [ warehouse ▾ ]        [ More ⚙ 2 ]    │  ≤4 inline
│                                                                          │
│ [ Drafts 12 ] [ Awaiting 4 ] [ Approved 31 ] [ Received 88 ]             │  KPI tiles (optional)
│                                                                          │
│ 20 of 143 results · Status: Active ✕ · Warehouse: Main ✕   [Clear]       │  result bar
│                                                                          │
│ ┌──────────────────────── table card ─────────────────────────────────┐  │
│ │ IDENTITY          STATUS      qty    value     date            ⋮    │  │
│ │ ─────────────────────────────────────────────────────────────────── │  │
│ │ ITM-0042          ● Active    120    4,300     12 Sep 2026      ⋮   │  │
│ │ Paracetamol 500mg                                                   │  │
│ └─────────────────────────────────────────────────────────────────────┘  │
│                        [ Load 50 more ]                                  │
└──────────────────────────────────────────────────────────────────────────┘
```

Rules that matter:

- **Six columns maximum.** Beyond that, scanning collapses.
- **The first column is a two-line identity cell** — code above (weight 600, tabular numerals),
  name below (xs, muted). This single cell replaces the two or three columns most lists were
  spending on code / name / Arabic-name.
- **Numbers are right-aligned with tabular figures** so columns compare down the page.
- **No "View" button column.** The whole row is clickable.
- **Row actions collapse into a single kebab (⋮)** when there is more than one.
- **At most four filters inline**; anything more goes behind a "More filters" button with a count
  badge, opening a drawer. Several pages currently show nine controls wrapping to three rows,
  pushing the data below the fold.
- **The result bar is one line** carrying: count, active filter chips (each removable), and a clear
  action. It states *"20 of 143 results"* when the total is known, *"12 results"* when everything
  matching is loaded, *"20 loaded"* when the server does not count.
- **Loading is a skeleton shaped like the table**, not a spinner and not a bare "Loading…" line
  that gets shoved off screen when data arrives.
- **A failed load replaces the table** with a message and a Retry. It must never look like an empty
  result — that confusion was a real defect here.

### 5.2 Detail / record page — 16 pages

```
┌ ← Back to purchase orders                                               ┐
│                                                                          │
│ PO-2026-0184                          [● Approved]        [Send] [ ⋮ ]   │
│ MedSupply International · 14 lines                                       │
│ ─────────────────────────────────────────────────────────────────────    │
│ SUPPLIER          WAREHOUSE        CREATED         TOTAL      OPEN QTY   │  fact strip
│ MedSupply Intl    Main store       2 Sep 2026      48,200     320        │
│ ─────────────────────────────────────────────────────────────────────    │
│                                                                          │
│ ⚠ This order is partially received.                                      │  banner
│                                                                          │
│ ┌ Lines (14) │ Receive │ Progress │ History (6) ─────────────────────┐   │  tabs w/ counts
│ │                                                                     │   │
│ │  [ table ]                                                          │   │
│ └─────────────────────────────────────────────────────────────────────┘   │
└──────────────────────────────────────────────────────────────────────────┘
```

A record page answers four questions **in this order**: *What is this? Is it alright? What do I do
next? What is inside it?*

- **Back link is a quiet text link above the title**, not a button beside it. It is a way out, not
  an action on the record.
- **Status tag sits beside the title.** "Is it alright" is the second question and must not need a
  scan to find.
- **Fact strip:** 5–7 facts maximum, as `xs` muted label above `sm` weight-600 value, in a
  horizontal strip under the title. Secondary facts move into a tab. One page had **eighteen** facts
  in two card-wrapped definition lists that together outweighed the table they described.
- **Collection-shaped children become tabs, each carrying a count** so an empty one is visible
  without opening it.

**The action model is the most important rule on this page type.** Exactly three tiers:

1. **One primary**, filled, computed from the record's current status. A Draft offers Submit; an
   Approved order offers Send. Never both.
2. **At most one secondary**, outlined.
3. **Everything else in a kebab overflow**, destructive items last, behind a confirmation.

A finished record (Closed, Cancelled) offers **no primary at all** — a filled button that does
nothing is worse than no button.

> Why this is strict: one page rendered **15 buttons across two action bars 300 lines apart**,
> including three separate "Cancel" buttons on different status branches, each sitting beside a
> constructive action of identical weight.

### 5.3 Form page — 8 pages

```
┌ ← Back to adjustments ───────────────────────────────────────────────────┐
│ New adjustment                                                           │
│                                                                          │
│ ┌ Warehouse ▾ ──────────────┐ ┌ Note ─────────────────────────────────┐  │
│ └───────────────────────────┘ └───────────────────────────────────────┘  │
│                                                                          │
│ Lines                                                                    │
│ ┌ Item ▾ ────────┐ ┌ Before ┐ ┌ After ┐ ┌ Reason ▾ ─────┐ [🗑]           │  fixed grid
│ ┌ Item ▾ ────────┐ ┌ Before ┐ ┌ After ┐ ┌ Reason ▾ ─────┐ [🗑]           │
│ ＋ Add line                                                              │
│                                                                          │
├══════════════════════════════════════════════════════════════════════════┤
│ [Cancel]                                              [ Create draft ]   │  STICKY footer
└──────────────────────────────────────────────────────────────────────────┘
```

- **The footer is sticky.** A purchase order with twenty lines otherwise pushes its own Save button
  three screens below the fold, and the only way to submit is to scroll past everything you just
  typed.
- **Button order is fixed everywhere:** cancel on the leading edge, primary on the trailing edge.
- **Save failures appear in the footer**, not as a toast — a toast is gone by the time someone looks
  up from the field they were filling in.
- **Line-item arrays use a fixed grid**, not wrapping flex. Wrapping means the same field lands in a
  different place on each line and the columns stop reading as columns.
- Form content is capped at **64rem** — a two-field form stretched across a 24-inch monitor is both
  ugly and harder to fill in.

### 5.4 Dialogs — 46 of them, and they need your help

Currently at **ten different widths** (24 / 26 / 28 / 30 / 32 / 34 / 36 / 46 / 56 / 60rem). Nobody
decided this — each was sized by whoever wrote it. Two dialogs opened in sequence jump around the
screen for no reason a person can perceive.

**Design exactly two, plus a decision rule:**

| Case | Pattern | Count |
|---|---|---|
| Destructive confirm, no input | Confirmation dialog | ~6 |
| **Form, ≤8 fields, no table** | **Standard dialog — 32rem** | ~34 |
| **Contains a table, comparison or wizard step** | **Wide dialog — 60rem** | ~4 |
| Needs the record behind it visible | Side drawer | ~2 |

Dialogs share the form-page footer rules: fixed button order, errors inside the dialog, and a dialog
with a save in flight refuses to close (the record is mid-write; dismissing it would leave the person
unable to see whether it worked).

---

## 6. Components to design

### Already defined — please style these consistently

| Component | Notes |
|---|---|
| **Two-line identity cell** | Code (600, tabular) over name (xs, muted) |
| **Fact strip** | Horizontal, `xs` muted label over `sm` 600 value, hairline rules above/below |
| **Stacked fact list** | Same pairs in a responsive grid, for inside tabs |
| **KPI tile** | Label + icon chip + large value. Clickable → filters the list to that number. Has an "active" state when its filter is applied |
| **Status tag** | Uses a triad. Neutral for lifecycle, coloured only for attention |
| **Result bar** | Count + removable filter chips + clear |
| **Tab with count badge** | Small pill after the label |
| **Empty state** | Icon + title + subtitle + optional primary action |
| **Error state** | Same shape as empty, plus Retry. Distinct icon so it never reads as "nothing here" |
| **Skeleton** | Shaped like the content it replaces |
| **Row kebab** | Menu; destructive items last and coloured |
| **Sticky form footer** | Shadow justified — it genuinely floats |
| **Side drawer** | RTL-aware; blocks dismissal while busy |
| **Density toggle** | Comfortable / compact |

### Not yet solved — genuine design problems

1. **The dashboard.** Currently a link farm duplicating a 45-link sidebar that already has search.
   It should answer one question a pharmacist has at the start of a shift: *"what will bite me
   today?"* Suggested shape: an **alert lane** (expiring lots, approvals waiting, cold-chain
   excursions) rendered only when non-empty and collapsing to "All clear" — which is itself
   information; a **KPI row** where every tile links to the filtered list; and **at most two
   charts**. More than two and nobody reads any.
2. **Navigation.** 45 links + ~30 tab-hidden screens. Restructure around daily use, and make badges
   carry real signal.
3. **Filter overflow.** The "More filters" drawer with a count badge — how does it look, and how do
   the overflowed filters echo back into the result bar?
4. **Bulk selection.** Several lists could use it (bulk approve, bulk print). No pattern exists yet.

---

## 7. Domain vocabulary you will need on screens

Real terms, not placeholders. These carry specific meanings — please keep them.

**Documents:** Purchase requisition · RFQ (request for quotation) · Quotation · Purchase order ·
Goods receipt (GRN) · Quality inspection · Supplier return · Department requisition · Pick list ·
Stock transfer · Warehouse transfer · Cycle count · Adjustment · Disposal request · Recall ·
Consignment agreement.

**Lifecycles** (each stop offers exactly one expected next step):

```
Purchase order   Draft → Submitted → Approved → Sent → SupplierConfirmed
                 → PartiallyReceived → Received / FullyReceived → Closed
                 (Cancelled from most states)

Goods receipt    Posted → PendingInspection → PartiallyInspected → Inspected
                 (Voided)

Adjustment       Draft → Proposed → Authorized → Posted   (Cancelled)

Transfer         Requested → Approved → InTransit → Received → Closed

Disposal         Draft → Submitted → Approved → Disposed   (Rejected / Cancelled)
```

**Stock concepts:** Lot / batch number · Expiry date · Stock status (Available, Quarantined,
Blocked, Expired) · Reorder point · Target quantity · Weighted average cost · Bonus quantity ·
Open quantity · Variance · Cold chain excursion · Consignment (supplier-owned stock on our shelf).

**Numbers on screen:** quantities to 4 decimal places, money to 2, both tabular and right-aligned.
Document numbers look like `PO-2026-0184`, `GRN-2026-0421`.

---

## 8. Accessibility requirements — non-negotiable

- **WCAG 2.1 AA contrast** on all text, including status text on its tinted background.
- **Every input has a visible label.** Placeholder-as-label is forbidden: the moment someone types,
  the only indication of what the field was disappears, and a screen reader never had one.
- **Visible focus ring** on every interactive element: 2px `#0d9488`, 2px offset.
- **Whole-row activation** must work from the keyboard, and must not fire when an inner control is
  clicked.
- **Respect `prefers-reduced-motion`.**
- Icon-only buttons need an accessible name.
- Live regions announce result counts, so a server-side filter is perceivable without sight.

---

## 9. Screen inventory — all 72 pages

Design the archetypes; these are what they cover.

| Area | Pages | Archetype |
|---|---|---|
| Dashboard | 1 | Bespoke — triage board |
| Items | 2 | List, form |
| Item master data (categories, UoM) | 1 | Bespoke — tabbed hub |
| Barcodes | 1 | Bespoke |
| Warehouses | 1 | Bespoke — master/detail with locations |
| Suppliers | 3 | List, catalog, scorecard |
| Supplier scorecards | 1 | Report |
| Manufacturers | 1 | List |
| Procedure templates | 2 | List, hub (demand calculator + versions) |
| Requisitions | 3 | List, detail, form |
| RFQs | 3 | List, detail (with quote comparison), form |
| Supplier contracts | 2 | List, detail |
| Purchase orders | 3 | List, detail (largest — 4 tabs), form |
| Invoice matching | 1 | Bespoke — 3-way match |
| Goods receipts | 2 | List, detail (batches + discrepancies) |
| Quality | 4 | Worklist, inspection, quarantine, supplier returns |
| Issues | 2 | List, form |
| Distribution | 6 | Requisitions, transfers, pick lists (list + detail each) |
| Warehouse transfers | 3 | List, detail, form |
| Reservations | 1 | List |
| Cycle counts | 3 | List, detail (count sheet), form |
| Adjustments | 3 | List, detail, form |
| Returns | 2 | List, detail |
| Disposals | 2 | List, detail (evidence trail) |
| Recalls | 2 | List, detail (affected patients + blocked lots) |
| Consignment | 2 | List, detail |
| Replenishment | 1 | Report + suggested orders |
| Warehouse shortages | 1 | Report |
| Expiring stock | 1 | Report |
| Cold chain | 1 | Report |
| Stock overview | 1 | Report |
| Stock valuation | 1 | Report |
| Spec reports | 1 | Report hub |
| Ledger | 1 | Audit trail (append-only, infinite) |
| Analytics | 1 | Charts |
| Classification | 1 | ABC/VED analysis |
| Item movement analysis | 1 | Report |
| Traceability | 2 | Trace explorer, consumption |
| Audit log | 1 | Activity trail |
| Integration | 1 | Bespoke |

---

## 10. What NOT to change

These are settled and re-deriving them would cost more than it gains:

- The teal `#0f766e` brand colour and the token names.
- The near-black sidebar as fixed chrome.
- Desktop-first. This is not a phone product.
- Load-more paging rather than numbered pages (the API is cursor-based).
- Table density as a user preference.
- Bilingual EN/AR with full RTL mirroring.

---

## 11. Deliverables that would help most

In priority order:

1. **The three archetypes** — list, detail, form — each in a realistic populated state, plus their
   empty, loading and error states.
2. **The dashboard**, redesigned as a triage board.
3. **The two dialog sizes** and the confirmation dialog.
4. **Navigation**, restructured around daily use with meaningful badges.
5. **A component sheet**: tags, KPI tiles, identity cells, fact strips, result bar, tabs with
   counts, empty/error/skeleton states, row kebab.
6. **One RTL Arabic screen** proving the mirroring works and nothing clips.
7. **A dark theme pass**, if there is appetite — the token structure already supports it.

**Please show realistic data.** Real drug names, real document numbers, realistic quantities and
dates, and at least one screen with a genuine problem on it — an expiring lot, a blocked recall
batch, a receipt with a discrepancy. A design that only ever shows the happy path hides exactly the
cases this system exists for.
