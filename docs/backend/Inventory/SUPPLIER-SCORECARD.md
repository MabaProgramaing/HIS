# Supplier scorecard: one query, one DTO, one calculation

*2026-09-12 (HIS-035).*

## What there is

| | |
|---|---|
| Query | `Features/Inventory/SupplierPerformance/SupplierScorecardFeature.cs` — `GetSupplierScorecardsQuery(PeriodStart, PeriodEnd, SupplierId?, OnTimeWeight, QualityWeight, FillRateWeight)` |
| DTO | `SupplierScorecardReportDto { PeriodStart, PeriodEnd, SuppliersRated, SuppliersUnrated, Scorecards: SupplierPeriodScorecardDto[] }` |
| Endpoint | `GET /api/v1/inventory/supplier-scorecards?periodStart=&periodEnd=&supplierId=&onTimeWeight=&qualityWeight=&fillRateWeight=` |
| Permission | `inventory:suppliers:scorecard` |
| Facility scope | `IInventoryFacilityScopedQuery` on the purchase orders' warehouse (see `FACILITY-SCOPING.md`) |
| Tests | `tests/.../Features/Inventory/SupplierPerformance/SupplierScorecardTests.cs` (incl. HIS-017's `AVoidedReceipt_ContributesNothing_EvenAfterItWasInspected`) |

Three measures — on-time (against the confirmed date, falling back to requested), quality
(inspection acceptance), fill rate (received / ordered, capped at 100) — weighted into a score and a
grade, with every ratio null rather than zero when its denominator is empty. Voided receipts and
reversed inspections contribute nothing.

## What was removed, and why

Until HIS-035 there were two calculations. The other one — `SupplierScorecardCalculator` in
`Features/Inventory/Suppliers/` with `GetSupplierScorecardQuery` (one supplier),
`ListSupplierScorecardsQuery` (ranking) and its own `SupplierScorecardDto` (delivery timeliness,
fulfilment completeness, price consistency, all-time, no period) — answered the same question with
different arithmetic. HIS-017 fixed voided-receipt counting in both, separately, which is exactly the
divergence a second path invites. The period query was kept because it is the spec §28 scorecard,
carries the richer signal set (discrepancies, cold chain, open returns), is facility-scoped, and is
what the ranking page already used.

**Price consistency** was the one measure only the removed path had. It is not carried over — the task
was to end the duplication, not to add metrics — and if it is wanted it belongs as a fourth measure
in the surviving query, not as a second query.

## Retired routes

Both answer `410 Gone` with a `ProblemDetails` whose `detail` names the surviving endpoint. Remove
them a release after no client calls them (both frontend callers were moved in the same commit):

- `GET /api/v1/inventory/suppliers/{id}/scorecard` → `/inventory/supplier-scorecards?supplierId={id}&periodStart=…&periodEnd=…`
- `GET /api/v1/inventory/ledger/supplier-scorecards` → `/inventory/supplier-scorecards?periodStart=…&periodEnd=…`

## Frontend

`frontend/his-inventory/src/app/supplier-scorecards/` owns the model (`SupplierScorecard`,
`SupplierScorecardReport`) and `ScorecardService`. The ranking page (`/supplier-scorecards`), the
per-supplier page (`/suppliers/:id/scorecard`, trailing 12 months, `supplierId` filter) and the
warehouse-shortages fill-rate badge all read from it. `SupplierService` no longer has scorecard
methods.
