# Changelog

One entry per task, newest first. Each names what a user can now do, the files that changed, any
migration, and how it was verified. Commit URLs are in `.control/LOG.md` (untracked) and on the branch.

## HIS-041 · Inventory alert rules: commands, endpoint, seed and the "Alert rules" page · 2026-09-12

- An inventory administrator can now decide who is told about each of the seven alertable events —
  low stock, expiring stock, temperature excursion, recall, minimum shelf life, receipt discrepancy,
  kanban bin empty — per role, group-wide or per facility; switch a rule off; delete it. Until now no
  rule could be created, so every inventory alert was silent by construction.
- A fresh install alerts somebody: on startup, each alertable event without any rule gets one
  group-wide rule for the **Inventory Controller** role (idempotent; a decision already made — even a
  switched-off or deleted rule — is left alone).
- New permissions `inventory:alert-rules:read` / `:manage`, granted to Inventory Controller.
- API: `GET/POST /api/v1/inventory/alert-rules`, `GET …/catalog` (events, roles, facilities),
  `POST …/{id}/active`, `DELETE …/{id}`; a duplicate (event, facility, role) is 409.
- Files: `Features/Inventory/Alerting/AlertRuleFeature.cs`, `InventoryAlertCatalog.cs` (`EventTypes`),
  `Persistence/Seed/InventoryAlertRuleSeeder.cs`, `IdentitySeeder.cs`, `Program.cs`,
  `Controllers/Inventory/InventoryAlertRulesController.cs`, `AlertRuleTests.cs`;
  `his-inventory/src/app/alert-rules/*` (page, service, models, specs), `routes/alert-rules.routes.ts`,
  nav group "Settings", i18n `alertRules.*` en/ar.
- No migration (`InventoryAlertRules` table already existed).
- Verify: backend `~AlertRule|~Alerting` 19/19; his-inventory lint OK, 79/79, production build OK (659.00 kB).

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
