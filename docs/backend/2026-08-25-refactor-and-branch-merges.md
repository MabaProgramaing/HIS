# Refactoring pass + branch merges (2026-08-25)

## Branches merged into main

- **7mza** (inventory Phases 1-3): `dotnet test` now runs in CI (was build-only), item barcode
  + lookup endpoint, XML docs + `ProducesResponseType` on inventory controllers, and a fix for a
  live Stock Overview 500 (a conditional inside a `GroupBy`/`Sum` still on `IQueryable`, which
  Npgsql can't translate).
- **Arikat** (HR Phases 9-11): Compensation & Benefits, Performance & Talent, Employee Relations
  & Occupational Health (backend + frontend). Recurring `hr-nav` conflict resolved as before --
  new links joined the shared `gl-module-nav` list with PrimeIcons rather than the emoji nav.
- **feature/emr**: stale PROGRESS.md note fix.

Snapshot verified after each merge with `dotnet ef migrations has-pending-model-changes`.

## Findings and fixes

### P1 — Correctness

**Inventory commands 500ing under the shared transaction pipeline.** The three inventory
handlers (post transaction, reverse transaction, create goods receipt) predate the MediatR
`TransactionBehavior` the EMR module added, and each opened its own transaction via
`ExecuteInTransactionAsync`. With the pipeline already holding one per command, the nested
`BeginTransaction` throws "connection is already in a transaction" -- so every ledger post,
reversal, and goods-receipt confirmation had been returning 500 since that merge. Handlers now
rely on the pipeline's transaction; their pg advisory lock is transaction-scoped, so atomicity
and lock lifetime are unchanged. A new test sends the command through a mediator configured with
`TransactionBehavior` (direct handler tests bypass the pipeline, which is why none caught it).

### P2 — Security

**Entire Inventory API was unauthenticated.** All nine inventory controllers shipped without
`[Authorize]` while every EMR/HR controller has it. Confirmed live: `GET /inventory/items`
returned 200 with no token in production, HR's equivalent correctly returned 401. Added
`[Authorize]` to match the rest of the API.

**Inventory had no per-command authorization (second pass).** Following the `[Authorize]` fix
above, a permission audit found every EMR command/query (75/75) and HR (354+45) carries
`IRequirePermission` -- which the pipeline's `AuthorizationBehavior` enforces -- but Inventory had
0/25, so any authenticated user could read or mutate stock regardless of role. Added
`IRequirePermission` to all 42 inventory commands/queries (`inventory:<resource>:read|write`),
seeded the 19 matching permissions as an `InventoryPermissions` group, and added
`AuthorizationBehavior` tests. Intended security tightening; the Administrator role auto-receives
every seeded permission, so admins are unaffected.

### P5 — Warning cleanup

The merges raised the backend warning count from 8 to 36. Back down to the 6 pre-existing
API-versioning analyzer suggestions (AV0013/15/16/29/30 -- config choices, out of scope):

- **PayrollCalculationRunner** CS8602 possible-null-deref: the null-check went through an
  intermediate bool the compiler couldn't follow across; checking `existingPayslip is null`
  directly narrows it, same behavior.
- **ConsultationsController** CS0108: the POST action `Request` hid `ControllerBase.Request`;
  renamed to `RequestConsultation` (no route/nameof dependency).
- **LeaveWorkingDaysCalculator** CS1734: paramref to a non-existent parameter.
- CS1573 (partial param docs) added to the two projects' existing CS1591 `NoWarn` -- same
  "document the non-obvious params only" convention the EMR controllers already follow.

### P4 — Performance

**Three N+1 loops in HR command handlers.** `GeneratePayrollBankBatch` did a `GetById` per
payslip to read the bank account (a locked run can hold hundreds) -- now one keyed query for all
payable employees. `CreateInsuranceEnrollment` (dependent-ownership) and `ScheduleInterview`
(panel-member existence) looped one query per id; folded into a single `Contains` query each
(small inputs, so mostly clarity -- the insurance one now reads as an explicit ownership check).
All three preserve the same validation outcomes and error codes.

### P3 — Duplication

**Shared the ItemDto projection** across ListItems / GetItemById / GetItemByBarcode, which each
carried an identical copy of the category + base-UoM double join and 15-field mapping. Extracted
to a `ProjectToDto` IQueryable extension (stays a query composition, so EF still emits one SQL
statement per query); the 50 existing item query tests pass unchanged.

**Shared the purchase-order status→severity map** (frontend) that the list and detail pages had
each defined locally and identically; moved next to `PurchaseOrderStatus` in the models file.

## Deliberately NOT done

- **No generic CRUD service extraction** for the 67 near-identical HR frontend services. Each has
  its own URLs/types/signatures and already sits on the shared `ApiClient`; a deeper abstraction
  would trade readability for a few saved lines (wrong-abstraction risk).
- **No splitting of the large HR page components.** Their size is mostly inline template for
  genuinely complex screens; splitting to cut line count is not a real improvement, and they're
  actively-developed Arikat work.
- **No PrimeNG conversion of the HR module** (107 components, ~297 raw `<select>` + 89 raw
  `<table>`, imports no PrimeNG at all). It's the largest remaining frontend inconsistency, but a
  100+ file conversion would collide with every in-flight Arikat PR -- a coordination decision for
  the team, not a safe autonomous refactor. Documented here as the known follow-up.
- **Left the six inline active-status tags** in inventory: a one-line ternary per row is clearer
  inline than behind a shared component and its per-page import (unlike the status→severity map,
  which is real mapping logic worth centralizing).

## Validation

Backend build: 0 errors, 6 (pre-existing) warnings. Backend tests: 841/841
(Domain 450, Application 391). Frontend build (production) / test / lint: 8/8 each.
Security fix verified live on production with a real admin account (read + write to inventory
succeed with the auto-granted permissions; unauthenticated is 401; test data cleaned up).
No intentional external behavior changes beyond the documented bug/security fixes.
