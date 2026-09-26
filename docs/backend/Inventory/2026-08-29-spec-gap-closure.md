# Inventory spec-gap closure — phase log

Started 2026-08-29. Closes requirements named in
`Hospital_Inventory_System_Requirements_EN_Shared_Platform_Ready.docx` that the module did not have,
as distinct from the two earlier polish passes. Section references are to that document.

## Phase 1 — Costing and inventory valuation (§25) — done

**The gap.** `InventoryTransaction` carried no cost of any kind. The stock valuation report
documented itself as *"an approximation, not true costing"*: it valued all stock at the most recent
`GoodsReceiptLine.UnitCost`, which §34 forbids — *"costing uses effective/historical data and must
not depend on mutable current values without versioning."* A purchase at a new price silently
revalued every movement that had already happened.

**What was built.**

- `InventoryTransaction` gained nullable `UnitCost`, `TotalCost` and `CostMethod`, stamped once by
  `ApplyCost` and never recalculated. The row stays append-only; a second `ApplyCost` throws.
  Nullable is deliberate — rows posted before costing existed, and items never received at a
  recorded price, read as *cost not known*, never as free.
- `ItemCostState` (new table, one row per item and warehouse) maintains the running weighted
  average. Per warehouse rather than global: the same item bought under different contracts for two
  facilities genuinely has two costs, and averaging them makes both wrong.
- `InventoryCostProjector` is the application seam, a sibling of `StockBalanceProjector` and called
  the same way — after the ledger row is appended, inside the same transaction. `ReceiveAsync` is
  the only entry point that accepts a purchase price; every other movement goes through `ApplyAsync`
  and is valued at the average in force. Status moves are skipped: quarantining stock does not
  change what it cost.
- Internal transfers preserve cost (§25.2). The out leg relieves the source at its average and the
  in leg absorbs exactly that figure, so moving stock between warehouses creates no purchase cost.
- `GetStockValuationQueryHandler` now prefers the maintained average, per item and warehouse, and
  falls back to the last receipt price only where no cost state exists yet. Each line reports which
  basis produced it and the summary counts both, so the report can say how much of the total still
  rests on the fallback. The "approximation" disclaimer is gone; `IsApproximate` is now computed and
  goes false once every line is on the average.
- New permission `inventory:cost:view` (§31.1 names Cost View in its own right). The valuation query
  moved off `inventory:reports:read`: seeing how much stock there is and seeing what it is worth are
  different rights.
- `InventoryCostPostedDomainEvent` (§36, Finance Integration) carries both the movement's cost and
  the resulting average — a finance consumer needs the first to post and the second to reconcile.

**Migration.** `20260829200746_InventoryCosting` — three nullable `AddColumn` and one `CreateTable`.
Additive; no existing row or behaviour changes.

**Seed data.** Seeded goods receipts are now costed from their PO line prices, so a fresh database
opens the valuation page on real weighted averages. Items ordered across two POs at different prices
produce a genuinely blended cost, which is the case worth being able to see.

**Frontend.** The valuation page gained a cost-basis column (weighted average / last receipt price)
and its banner is now conditional — informational when the report is exact, a warning only while
some lines still use the fallback. En/Ar strings added.

**Tests.** 18 domain (`ItemCostStateTests`, plus the append-only cost rules on
`InventoryTransactionTests`) and 11 application (`StockValuationCostingTests`). The two that matter
most are the spec's own rules: a receipt at a new price does not change what earlier movements were
worth, and an internal transfer moves value between warehouses without creating any.

Suite after this phase: **1465 domain + 1664 application**, all passing.

## Phase 2 — Supplier contracts and pricing (§27) — done

**The gap.** No contract entity existed anywhere. `SupplierItem` covered §27.1 multi-supplier pricing
well, but §27.2 contract pricing and §27.3's *"flags PO price variance"* had no counterpart — and §43
lists **Supplier Contract Variance** as a mandatory end-to-end scenario with zero mentions in the
test suite.

**What was built.**

- `SupplierContract` (header) with currency, effective window, payment and delivery terms, facility
  scope and status; `SupplierContractLine` with effective-dated prices, minimum order quantity and a
  permitted substitute; `SupplierContractVolumeBreak` for §27.2 volume price breaks. Breaks are
  thresholds rather than bands, so ordering above the highest still earns that price.
- §27.3 versioning: `Reprice` closes the current line the day before the successor starts and opens
  a new one. Never an overwrite — a purchase order raised last month still explains its price. The
  domain refuses to back-date over an existing price for the same reason.
- §27.3 expiry: `IsActiveOn` is the single place the judgement is made, and it accounts for both
  termination and a window that has simply passed. Nothing deletes, so an ended contract stays
  readable while never being treated as active.
- **PO price variance** — the §43 scenario. `ContractPricingService` prices every purchase order line
  against the contract in force at creation and records the contract reference, the contract price as
  at the check, and the percentage departure. Above a 5% tolerance the line is flagged and
  `PurchaseOrderPriceVarianceDetectedDomainEvent` is raised. It flags and never blocks: a buyer may
  have a legitimate reason to order off-contract, and refusing the order would push the work outside
  the system. A facility-scoped contract wins over a group-wide one.
  The contract price is stored on the line rather than looked up later, because the contract can be
  repriced tomorrow and the line has to keep explaining the decision actually made.
- **Supplier standing** (§26.1): `SupplierStanding` (Approved / Restricted / Suspended / Blacklisted)
  with a mandatory effective date and reason. Deliberately separate from `IsActive` — deactivating a
  supplier is administrative tidy-up, suspending one is a sanction somebody will be asked to justify.
  Certifications and licence validity remain out of scope; they are a sub-domain of their own rather
  than something to half-build here.

**Migration.** `SupplierContracts` — three new tables and eight nullable columns. Additive.

**Seed data.** An active pharmaceutical contract whose price for one item (0.10) is under what the
seeded purchase order paid (0.11), so a fresh database opens the variance worklist with a real
flagged line instead of an empty table nobody can evaluate; a second item priced exactly on contract
for comparison; a volume break; a lapsed contract for the §27.3 case; and one supplier under a
recorded Restricted standing. The seeder builds purchase orders directly rather than through the
command handler, so the pricing check is invoked there explicitly.

**Frontend.** A contracts list with a price-variance tab, and a detail page that dims superseded
prices and warns when a contract has lapsed. En/Ar strings added; nav entry under Procurement, since
a contract is a commercial instrument rather than master data.

**Tests.** 20 domain (`SupplierContractTests`) and 15 application (`ContractPriceVarianceTests`),
including the §43 scenario end to end and the §27.3 control that an expired contract is never priced
against.

Suite after this phase: **1485 domain + 1679 application**, all passing.

## Phase 3 — Replenishment planning (§19) — done

**The gap.** Par levels and kanban existed, but §19.1 requires a *Suggested Purchase Requisition or
Suggested Internal Transfer* and §19.2 lists ten planning inputs. Only two existed as fields, and the
entire computation was `held <= reorderPoint`. Supplier lead time had sat on `SupplierItem` since the
catalogue was built and was read by nothing.

**What was built.**

- `ReplenishmentSuggestion` stores the recommendation *and the arithmetic behind it* — stock on hand,
  reorder point, par, safety stock, average daily consumption, the window it was averaged over, lead
  time, quantity on order, reserved quantity, and lead-time demand. That is the §19.3 requirement
  that planning be "transparent and auditable enough for inventory planners to understand the
  recommendation"; a row holding only an answer would satisfy nobody.
- Overrides preserve the original (§19.3). `SuggestedQuantity` never changes; the planner's number
  lands in `OverriddenQuantity` with a mandatory reason. Without the original, nobody can later tell
  whether the planner or the formula was closer to right.
- `ReplenishmentPlanner` computes against real inputs: consumption from the ledger over a 90-day
  window (issues only — a transfer out is not the hospital using something), lead time from the
  preferred approved supplier, open purchase orders deducted so the same shortfall is not ordered
  twice, and reserved stock counted against availability rather than towards it.
- §19.3, not a commitment: accepting a suggestion raises a **draft** purchase requisition through the
  existing command, which then follows the normal approval seam. The suggestion never bypasses it.
- Regenerating replaces only open suggestions. One a planner has accepted, overridden or dismissed is
  a record of a decision and outlives the next planning run.

**Not included, stated rather than implied.** Seasonality, historical demand variability, scheduled
procedures and admissions, and supplier pack-size constraints are named in §19.2 and are not
modelled. Each is a forecasting problem in its own right, and a suggestion that claimed to account
for seasonality by ignoring it would be worse than one that says it does not.

**Migration.** `ReplenishmentSuggestions` — one new table. Additive.

**Seed data.** Supplier-item relationships with realistic lead times (pharmaceuticals 21 days,
consumables 5–7, lab reagents 30) — these did not exist at all before, so lead time was null for
everything on a fresh database. The planner then runs once at seed time, so the suggestions screen
opens with real recommendations carrying their inputs.

**Frontend.** A suggestions tab on the replenishment page showing every input beside the recommended
quantity, with recalculate and dismiss actions. En/Ar strings added.

**Tests.** 11 domain (`ReplenishmentSuggestionTests`) and 12 application
(`ReplenishmentPlannerTests`). Each §19.2 input has a test proving it actually changes the answer —
open orders suppress a suggestion, reservations trigger one that raw stock levels would not, a draft
order does not count as supply, and a transfer out is not counted as consumption.

Suite after this phase: **1496 domain + 1691 application**, all passing.

## Phase 4 — Event catalog, reports, stock count and the negative-stock guard — done

Four independent items, each named in the spec and each with no code.

**Expiry events (§18.2, §36, §42).** `ItemExpiringSoon` and `ItemExpired` are demanded three separate
times and had no constant. Expiry existed only as a report somebody had to remember to open, which is
the wrong shape for the problem: stock expires whether or not anyone ran the report, and by the time
a weekly review notices, the window in which the goods could still have been used, transferred or
returned has closed. `StockExpiryHostedService` now sweeps hourly and raises events at 90, 30 and 7
days, and once on the day a lot expires. Three thresholds rather than one because they call for
different responses — at 90 days stock can be transferred to a site that will use it, at 30 it can be
prioritised for issue, at 7 the question is whether it can be returned. Each fires only on the day
the threshold is crossed; a notification that repeats daily is one people learn to ignore. Lots with
nothing left on hand are skipped, since an expired lot consumed months ago would only bury the ones
that matter.

**Event catalogue (§36).** Twenty missing constants added, covering the procurement lifecycle
(requisition created/submitted/approved/rejected, PO created/sent, supplier confirmed), stock control
(count started, variance detected, disposal requested, recall created, status changed) and the events
raised by phases 1–3 (cost posted, contract activated, price variance, replenishment suggested).
Outbox translators written for the six that had a producer.

**Four §38 reports** that had no code:

- **Stock Aging** ages quantity against the receipts that brought it in, oldest first. A warehouse
  holding 100 units that received 60 last week and 40 a year ago has a problem in the 40, and a
  single average age would hide it. Quantity no receipt accounts for — an opening balance, a positive
  adjustment — is aged into the oldest bucket rather than dropped, since unexplained stock is exactly
  what the report exists to surface. Values at the §25 weighted average, unknown where there is none.
- **Inventory Turnover** by item and category. A null ratio means the item was not stocked at all,
  which is a different finding from a turnover of zero — reporting both the same way would let dead
  stock hide among items the hospital does not carry.
- **Purchase Analysis** by supplier, with lead time *measured* from order to first receipt rather
  than read off the supplier record, which is what was promised rather than what happened. The
  average price is weighted by quantity, so a 1000-unit line moves it more than a 10-unit one.
- **Open Commitments**: order lines not yet received, with remaining quantity and value. Requisitions
  are counted rather than itemised — an approved requisition is a stated need, not a quantity anyone
  has committed to buy, and listing its lines beside real orders would overstate what is on its way.

**Stock count (§23).** `StockCountType` (full / cycle / spot / location / category), a blind-count
flag, and location, batch, serial and status on the count line. Recount preserves the first count
beside the second with a mandatory reason: the pair is the evidence, since a recount that agrees
confirms a real variance and one that does not says the first count was the problem. A count that has
started cannot be reconfigured — turning it blind halfway through would mean half its lines were
counted against a visible baseline. Together these make §43's Stock Count scenario runnable.

**Negative stock (§34).** `StockBalance.Adjust` now refuses to take a bucket below zero. Twelve
handlers already check availability, so it never fires in practice — which is the reason to have it:
availability checks live in application code, and one new caller that forgets one would breach a core
invariant silently, leaving a negative balance every downstream report quietly believes. The full
suite passing unchanged confirms no existing caller relied on the old laxity. `SetQuantity` is
deliberately exempt: the ledger rebuild restates the projection from the authoritative transactions
rather than moving stock, and guarding it would leave a damaged projection unrepairable.

`RecallAction` was listed as the lowest-value item and to be dropped rather than rushed. It is
dropped, and carried into the follow-up plan.

**Migration.** `StockCountAndExpiry` — eight nullable columns. Additive.

**Seed data.** A blind full-inventory count with one line counted short, recounted, and confirmed
short — the §43 scenario as a worked example, with the other lines counting clean for contrast.

**Frontend.** An analysis-reports page with the four reports as tabs. En/Ar strings added.

**Tests.** 14 domain (`StockCountAndGuardTests`) and 22 application (`StockExpirySweepTests`,
`SpecReportsTests`).

Suite after this phase: **1510 domain + 1713 application**, all passing.

## Phases 5-9 — Frontend redesign — pending

Added at the user's request during Phases 1 and 2. The problem is structural rather than cosmetic:
there is no shared page layout component, so every page hand-rolls its own wrapper and they have
drifted apart. The purchase requisitions page is the clearest example — a full-bleed unstyled table,
an unaligned filter bar, a detached "My requisitions only" checkbox label, and a bare "No results
found" where the empty-state block should be — but it is one of many.

- **Phase 5 — Layout foundation — done.** `InventoryPageComponent` gives every screen one frame: app
  shell, sidebar nav, page wrapper, and a header with title, optional subtitle and a projected
  actions slot.

  The root cause turned out to be worse than drift. `requisitions/` and `rfqs/` **had no stylesheet
  at all** — six pages rendering as full-bleed unstyled markup, which is exactly the purchase
  requisitions screenshot: no card, an unaligned filter row, a detached "My requisitions only"
  checkbox label, and a bare "No results found" where the empty state belongs. Nothing failed; there
  was simply no way to notice short of opening each page.

  Two structural fixes so it cannot recur: the shared classes templates use directly
  (`.inventory-kpi-grid`, `.inventory-kpi-card`, `.inventory-table`, `.inventory-empty`) moved from
  the per-page partial into the global stylesheet, since a class applied from a template should not
  depend on the page remembering an import; and a component replaces the copied shell markup,
  because a component cannot be forgotten the way a stylesheet can.

  Both folders got the stylesheet they never had, the list pages moved onto the shared component with
  real filter bars and empty states, and `stock-overview` was moved off the older generic layout
  mixins onto the shared inventory ones its neighbours use.
- **Phase 6 — Tables and empty states — done.** Four tables rendered a bare translated string where
  the empty state belongs, so an empty table read as a broken one: nothing said whether the filter
  was too narrow or the feature had simply never been used. Those now use the shared empty state, and
  two pages that had defined their own `__empty` class duplicating it were pointed at the shared one.

  Numeric alignment was re-declared on thirteen pages under two competing names (`__qty-col` and
  `__numeric`), which is why some tables lined their figures up and others did not. One global
  `.inventory-numeric` replaces both; the local declarations were deleted rather than left as dead
  rules.
- **Phase 7 — Forms, filters and dialogs — done.** The filter bars turned out to be fine: every one
  already used the shared mixin. The duplication was in the controls inside them.

  A checkbox and its label were styled on 26 pages under two dozen different names, which is why the
  requisitions screenshot showed a label floating away from its box. A form field was declared on 43
  pages, and dialog buttons under three different names. All three now have one global class, and the
  rules they replaced were deleted — 114 of them across 42 stylesheets — rather than left as dead
  code.

  The checkbox rule styles its container rather than assuming a child label, because both shapes
  exist in the templates: a `div` holding a checkbox and a sibling label, and a `label` wrapping its
  own checkbox. A rule that handled only one would have left 36 of them unstyled.
- **Phase 8 — Page-by-page sweep — done.** All 72 inventory pages now sit on the shared layout
  component; none carries its own copy of the shell markup. That copying is what let the layout drift
  and what allowed two folders to ship with no stylesheet without anything looking obviously wrong.

  Three shapes needed different handling. List pages with a static header lifted their title and
  subtitle into the component. Pages that keep dialogs inside the shell needed the wrapper matched by
  brace depth rather than assumed to sit before the closing tag, so their dialogs now follow the page
  component rather than nesting in its content. Detail and form pages render their title from data
  that has not loaded yet, so they pass `bare` and keep their own header — they still lose the copied
  frame, which is the part that drifted.

  The `no-print` flag on the sidebar moved into the component too. Three printable pages each set it
  themselves; a new printable page now gets it without having to know.
- **Phase 9 — Visual polish and RTL — done.** RTL was in better shape than expected: no page used a
  physical `text-align`, and the shared classes already used logical `end`. The five real breaks were
  the required-field asterisk, which used `margin-left` and so put its gap on the wrong side in
  Arabic; those are now `margin-inline-start`.

  Colour fallbacks were the bigger inconsistency. Eleven stylesheets wrote `var(--gl-color-danger,
  #dc2626)` and friends with three different reds among them. The token is always defined so no
  fallback ever fired, but three different reds in the source read as three different intentions;
  they are removed so the token is the only answer. Print styles keep their fixed colours, with a
  comment saying why — paper has no theme, and a colour tuned for a screen background is not the
  right ink on a printed sheet.

  Spacing was split roughly evenly between raw rem values and the spacing scale. Every raw value
  mapped exactly onto an existing token, so 139 of them across 33 stylesheets were converted.
