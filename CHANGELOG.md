# Changelog

One entry per task, newest first. Each names what a user can now do, the files that changed, any
migration, and how it was verified. Commit URLs are in `.control/LOG.md` (untracked) and on the branch.

## HIS-040 · Close the last facility-scope and permission holes · 2026-09-12

- A facility-bound user can no longer read another site's stock balances, availability, overview,
  issues, expiry, shortages, aging, turnover, KPIs, consumption, reservation coverage, pick
  suggestions, procedure demand, bin lists or putaway suggestions by naming a warehouse id: sixteen
  warehouse-bearing queries are facility-scoped; a required warehouse outside the caller's facility
  answers the same `Warehouse.NotFound` an unknown id gets.
- The expiring-stock report requires `inventory:reports:read` (it carried no permission at all).
- Two guards with no exemption set: every inventory query with a warehouse property is scoped, and
  every inventory request carries a permission — or `ISystemDispatchedRequest` for the two commands
  the hosted services send with no caller.
- Files: `Features/Inventory/Common/FacilityScope.cs` (`ContainsWarehouseAsync`), the sixteen query/handler
  files, `Common/Messaging/ISystemDispatchedRequest.cs`, `InventoryListFacilityScopeTests.cs`,
  `GetTopConsumedItemsQueryHandlerTests.cs`, `docs/backend/Inventory/FACILITY-SCOPING.md`.
- No migration.
- Verify: `dotnet build GreenLand.slnx -c Release` OK; `dotnet test … --filter ~FacilityScope|~Authorization|~ExpiringStock|~StockBalance` 76/76.
