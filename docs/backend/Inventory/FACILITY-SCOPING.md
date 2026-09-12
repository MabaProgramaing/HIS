# Facility scoping in inventory

A user bound to one facility sees that facility's documents and stock; a user holding
`inventory:reports:cross-facility:read` (or with no linked employee at all) sees everything.

## How it works

`FacilityScopeBehavior` runs for any request implementing `IFacilityScopedReportQuery`. Where a
restriction applies it overwrites the request's `FacilityId` with the caller's own facility before the
handler runs, so a client cannot widen its reach by asking for a different facility, or none.

Inventory queries implement `IInventoryFacilityScopedQuery` (`Features/Inventory/Common/FacilityScope.cs`),
which is the same contract with inventory's own cross-facility permission, and expose a settable
`Guid? FacilityId`. Handlers then filter with the `FacilityScope` extensions:

| Extension | Use |
|---|---|
| `query.InFacility(dbContext, facilityId, x => x.WarehouseId)` | a document that names one warehouse |
| `query.InFacility(dbContext, facilityId, x => x.WarehouseId)` (nullable) | a nullable warehouse; a row with none is hidden from a restricted caller |
| `query.InFacility(dbContext, facilityId, x => x.SourceWarehouseId, x => x.DestinationWarehouseId)` | a transfer — visible to both the sending and the receiving site |
| `query.InFacility(facilityId, x => (Guid?)x.FacilityId)` | an aggregate that carries its own facility |
| `FacilityScope.WarehouseIds(dbContext, facilityId)` | for a handler filtering through a join by hand |

Scoping runs **through the warehouse**. Most inventory documents carry no facility of their own: the
ledger's governing rule is one source of truth, and a facility copied onto every movement, receipt and
reservation would be a second one to keep in step. A row is in a facility when the warehouse it names
belongs to it. A null `FacilityId` (unscoped caller) leaves the query untouched.

All filters are applied at the query — `WHERE WarehouseId IN (SELECT Id FROM Warehouses WHERE
FacilityId = @facility)` — never after materialisation.

## Scoped queries (2026-09-12)

| Query | Scoped through |
|---|---|
| `GetStockValuationQuery` | transaction warehouse |
| `GetNavCountsQuery` | warehouse (per-facility cached) |
| `ListInventoryTransactionsQuery` | transaction warehouse |
| `ListPurchaseOrdersQuery` | order warehouse |
| `ListGoodsReceiptsQuery` | receipt warehouse |
| `ListPendingInspectionsQuery` | receipt warehouse |
| `ListQualityInspectionsQuery` | the inspected receipt's warehouse |
| `ListAsnsQuery` | ASN warehouse |
| `ListPurchaseRequisitionsQuery` | requisition `FacilityId` |
| `ListDepartmentRequisitionsQuery` | requesting **or** supplying warehouse |
| `ListCycleCountsQuery` | count warehouse |
| `ListStockReservationsQuery` | reservation warehouse |
| `ListStockTransfersQuery` | source **or** destination warehouse |
| `ListWarehouseTransfersQuery` | source **or** destination warehouse |
| `ListItemStockLotsQuery` | the lot's movements' warehouse (balances are per facility; the lot record itself is global) |
| `ListItemStockSerialsQuery` | serial's current warehouse (a serial with none is hidden) |
| `ListReplenishmentSuggestionsQuery`, `ListStockParLevelsQuery`, `ListKanbanBinsQuery` | warehouse |
| `ListPatientConsumptionQuery` | source warehouse |
| `GetSupplierScorecardsQuery` (the one scorecard, see `SUPPLIER-SCORECARD.md`) | the purchase orders' warehouse — a facility-bound reader scores suppliers on their own site's orders |
| `ListPickListsQuery` | supplying warehouse |
| `ListInventoryAdjustmentsQuery`, `ListReturnsQuery`, `ListSupplierReturnsQuery`, `ListDisposalRequestsQuery` | warehouse |
| `ListQuarantinedStockQuery` | stock balance warehouse |
| `ListConsignmentAgreementsQuery`, `ListConsignmentConsumptionsQuery` | warehouse |
| `ListTemperatureReadingsQuery`, `ListTemperatureExcursionsQuery` | warehouse |
| `ListRfidReadsQuery` | the reader's warehouse (a read with none is hidden) |
| `ListRfidTagsQuery` | last-seen warehouse, **or never seen** (`InFacilityOrUnplaced`) — a tag nobody has read has no site to be hidden from |
| the sixteen warehouse-bearing reads above (HIS-040) | the warehouse the request names or filters by — see "Warehouse-bearing reads" below |

## Facility-agnostic lists (2026-09-12, pass 2)

Every other `List*Query` under `Features.Inventory` implements `IFacilityAgnosticQuery`: it has no
warehouse dimension (items, categories, tags, unit conversions, barcodes, label templates,
classifications, manufacturers, suppliers, supplier items, contracts, price variances, units, the
warehouses and locations themselves, picking policies, procedure templates, kits, RFQs, quotations) —
or it is deliberately estate-wide: **`ListProductRecallsQuery`**, because a recall is a safety notice
and hiding it from a site would be the opposite of the point.

`InventoryListFacilityScopeTests.EveryInventoryListQuery_HasDecidedItsFacilityScope` guards this with
no exemption set: every list declares exactly one of the two markers, and a new list that declares
neither is a failing test, which is the point.

## Get-by-id (2026-09-12, HIS-026)

The URL must hide what the nav hides. Every `Get*ByIdQuery` (and `GetAsnQuery`,
`GetPurchaseOrderLifecycleQuery`, `GetColdChainStatusQuery`) of a facility-scoped document family
applies the same `InFacility` predicate before `FirstOrDefault`, so a caller bound to another facility
gets the ordinary **NotFound** — indistinguishable from an id that does not exist, which is the point:
a scoped caller cannot even learn the document is there. `GetByIdFacilityScopeTests` covers one per
family and its guard `EveryGetByIdOfAScopedDocument_IsFacilityScoped` fails on any `Get*Query` with a
`Guid Id` in a feature whose list is scoped but which is not scoped itself.

## Warehouse-bearing reads (2026-09-12, HIS-040)

A query that takes a `WarehouseId` reads one site's stock by construction, and sixteen of them —
the ledger reads (`GetStockBalanceQuery`, `GetStockAvailabilityQuery`, `GetStockOverviewQuery`,
`GetIssuesListQuery`), the reports (`GetExpiringStockQuery`, `GetWarehouseShortagesQuery`,
`GetStockAgingQuery`, `GetInventoryTurnoverQuery`, `GetInventoryKpisQuery`), the dashboard
(`GetConsumptionTrendQuery`, `GetTopConsumedItemsQuery`), reservations (`GetReservationCoverageQuery`),
picking (`SuggestPickLotsQuery`, `CalculateProcedureMaterialDemandQuery`) and the location reads
(`ListWarehouseLocationsQuery`, `GetPutawaySuggestionQuery`) — had no scope at all, so a facility-bound
user could name any warehouse in the estate. All implement `IInventoryFacilityScopedQuery` now:

- an **optional** warehouse filter is applied on top of `InFacility` (naming another site's warehouse
  yields an empty result, not that site's stock);
- a **required** single warehouse goes through `FacilityScope.ContainsWarehouseAsync` and answers the
  same `Warehouse.NotFound` an unknown id gets.

`ListWarehouseLocationsQuery` was `IFacilityAgnosticQuery` in pass 2 (the locations themselves are
master data); it is scoped now because the request names a warehouse, and a bin list is a picture of
that site. The guard `EveryWarehouseBearingInventoryQuery_IsFacilityScoped` fails on any inventory
query with a `WarehouseId` (or `SourceWarehouseId` / `SupplyingWarehouseId`) property that lacks the
marker — no exemption set.

### Permissions

`GetExpiringStockQuery` was the one inventory request with no `IRequirePermission`; it carries
`inventory:reports:read` like the shortages and valuation reports beside it. The guard
`EveryInventoryRequest_CarriesAPermission` now fails on any request without one. The two commands the
hosted services send with no caller (`SweepStockExpiryCommand`, `ExpireStaleReservationsCommand`) declare
`ISystemDispatchedRequest` instead — a request is one or the other, and the HTTP-facing sweep wraps the
system one in its own permission-gated command.
