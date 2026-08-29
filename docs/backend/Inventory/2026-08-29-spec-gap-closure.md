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

## Phase 2 — Supplier contracts and pricing (§27) — pending

## Phase 3 — Replenishment planning (§19) — pending

## Phase 4 — Event catalog and reports (§36, §38, §23, §34) — pending

## Phase 5 — UI/UX sweep — pending

Added at the user's request during Phase 1. Several inventory pages never received the shared
`inventory-page.scss` treatment the newer pages got: the purchase requisitions page renders as a
full-bleed unstyled table with an unaligned filter bar, a detached checkbox label, and a bare
"No results found" instead of the empty-state block. The sweep covers every inventory page against
the shared mixins rather than fixing them one at a time.
