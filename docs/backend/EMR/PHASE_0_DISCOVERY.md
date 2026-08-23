# Phase 0 — Existing System Discovery

Deliverable for Master EMR Spec §"PHASE 0 — EXISTING SYSTEM DISCOVERY". Produced 2026-08-23
by inspecting the actual repository (`c:\Users\abdmo\source\repos\greenland-his`) — every
claim below is evidence-based (file paths cited), not assumed.

## 1. Existing Architecture Assessment

### Backend (`backend/`, .NET 10)

Clean Architecture, 8 projects:

| Project | Path | Role |
|---|---|---|
| `GreenLand.Domain` | `src/Core/GreenLand.Domain` | Entities, value objects, domain events. Zero external deps. |
| `GreenLand.Application` | `src/Core/GreenLand.Application` | CQRS (MediatR), `Features/<Module>/<Feature>/{Commands,Queries,DTOs,Specifications,EventHandlers}`. |
| `GreenLand.Persistence` | `src/Infrastructure/GreenLand.Persistence` | EF Core `ApplicationDbContext`, `Configurations/<Module>/*`, `Migrations/`, interceptors. |
| `GreenLand.Identity` | `src/Infrastructure/GreenLand.Identity` | JWT, password hashing, TOTP, WebAuthn/FIDO2. |
| `GreenLand.Infrastructure` | `src/Infrastructure/GreenLand.Infrastructure` | Generic repository + UoW, `CurrentUserService`, `CacheService` (Redis), `AuditService`, email. |
| `GreenLand.API` | `src/Presentation/GreenLand.API` | Controllers, middleware, `Program.cs`. |
| `GreenLand.Application.Tests` | `tests/` | xUnit handler tests, SQLite in-memory fixture. |
| `GreenLand.Domain.Tests` | `tests/` | xUnit domain-entity tests. |

Key conventions (all reusable, all to follow for EMR):

- **Base entity**: `AuditableEntity` (`src/Core/GreenLand.Domain/Common/AuditableEntity.cs`) —
  `Id` (Guid v7), `CreatedAt/By`, `UpdatedAt/By`, `IsDeleted`, `DeletedAt/By`, `RowVersion`
  (concurrency token), domain-event bag. All entities inherit it. Soft-delete only —
  `Deleted` EF state is intercepted and converted to `Modified` in
  `AuditableEntitySaveChangesInterceptor.cs`; hard deletes never happen through EF. Global
  query filters (`SoftDeleteFilterFactory.cs`) hide soft-deleted rows by default;
  `GetByIdIncludingDeletedAsync` is the sanctioned bypass.
- **Security audit trail** (distinct from CreatedBy/UpdatedBy): immutable `AuditEvent` entity
  (`Entities/Shared/AuditEvent.cs`), event-type string constants in
  `Common/Constants/AuditEventTypes.cs` (dot-separated, e.g. `auth.login.succeeded`), written
  via `IAuditService.RecordAsync` (`AuditService.cs`) using a **separate `DbContext` instance**
  (`IDbContextFactory<ApplicationDbContext>`) so audit records survive command-transaction
  rollback. Read side: `GetAuditEventsQuery` → `AuditEventsController`.
- **Auth**: JWT bearer access token (short-lived, permission codes embedded as claims) +
  opaque refresh token (DB-persisted, rotated, family/reuse-tracked, httpOnly cookie on the
  frontend) + optional TOTP MFA + optional WebAuthn/FIDO2 passkeys. Authorization is
  **two-layered**: `[Authorize]` on controllers (any authenticated user) plus fine-grained
  permission checks **inside the MediatR pipeline** via `IRequirePermission { PermissionCode }`
  + `AuthorizationBehavior` (returns `Result` Unauthorized/Forbidden, not HTTP attributes).
  RBAC model: `Role` ↔ `Permission` ↔ `AppUser`, permission codes `<scope>:<resource>:<verb>`
  and `module:<name>` (module launcher gates). `module:emr` is **already seeded**
  (`IdentitySeeder.cs`) — no EMR permission codes beyond that exist yet.
- **CQRS**: MediatR marker interfaces `ICommand`/`ICommand<TResponse>`/`IQuery<TResponse>`/
  `IRequirePermission`/`ISkipTransaction` (`Common/Messaging/`). Pipeline order:
  `ExceptionHandlingBehavior → LoggingBehavior → ValidationBehavior → AuthorizationBehavior →
  TransactionBehavior → PerformanceBehavior`. Folder convention:
  `Features/<Module>/<Feature>/{Commands|Queries}/<VerbNoun>/<VerbNoun>{Command|Handler|Validator}.cs`.
  Commands typically use `IUnitOfWork`/`IGenericRepository` + a `Specification` for uniqueness
  checks and a domain factory method (`Entity.Create(...)`). Queries read directly off
  `IApplicationDbContext.AsNoTracking()` with ad hoc LINQ — **no repository indirection for
  reads**. Domain events flow through MediatR too (`IDomainEvent` →
  `DomainEventNotification<T>` → dispatched by `DispatchDomainEventsInterceptor`).
- **Data access**: `IApplicationDbContext` exposes one `DbSet<T>` per entity explicitly (no
  reflection discovery — new EMR entities must be added here by hand).
  `IGenericRepository<T>`/`IUnitOfWork` for writes. **Known bug**: `GetByIdAsync` returns
  `AsNoTracking()` but `Update()` re-attaches, which can double-track within one DbContext
  scope — documented via `ChangeTracker.Clear()` workarounds in Inventory tests, not fixed.
  Plan around this for EMR aggregates with complex graphs.
- **API conventions**: `Result`/`Result<T>` + `Error`/`ErrorType` (Failure/Validation/NotFound/
  Conflict/Forbidden/Unauthorized) instead of exceptions for expected failures, mapped to RFC
  7807 `ProblemDetails` by `ResultExtensions.ToActionResult`. Unexpected exceptions →
  `GlobalExceptionHandler` (`IExceptionHandler`) → 500 ProblemDetails with `traceId`. API
  versioning via `Asp.Versioning`, routes `api/v{version:apiVersion}/<module>/<resource>`.
  `[Idempotent]` attribute on POST creation endpoints. Controllers are thin: constructor-inject
  `ISender` only, delegate to MediatR, call `ToActionResult`.
- **Pagination**: `PagedResult<T>` (offset, `PageNumber/PageSize/TotalCount/TotalPages`) and
  `CursorPagedResult<T>` (keyset, `NextCursor/HasMore`) both first-class, chosen per query.
- **Validation**: FluentValidation, `AbstractValidator<TRequest>`, auto-discovered and run by
  `ValidationBehavior` (first failure surfaced).
- **DB**: PostgreSQL (Npgsql, retry-on-failure enabled). Schema-per-module (`"shared"`,
  `"inventory"`) via `builder.ToTable("X", "<schema>")`. One `IEntityTypeConfiguration<T>` per
  entity under `Configurations/<Module>/`, applied via `ApplyConfigurationsFromAssembly`.
  Migrations timestamp-prefixed, one per vertical slice, applied unconditionally at startup
  (`dbContext.Database.Migrate()` in every environment — deliberate, no separate migration
  step in the deploy pipeline).
- **Observability**: Serilog (console sink + `UseSerilogRequestLogging`), OpenTelemetry
  tracing/metrics (console exporters), `ILogger<T>` throughout, MediatR `LoggingBehavior`/
  `PerformanceBehavior`. Hangfire dashboard wired (`/hangfire`, Postgres storage) but no job
  code exists yet — available for EMR background work (e.g. follow-up-due scans) later.
- **Testing**: xUnit, `GreenLand.Domain.Tests` (pure entity logic, no DB) and
  `GreenLand.Application.Tests` (handler tests against a real `ApplicationDbContext` on SQLite
  in-memory via `SqliteInMemoryFixture`, hand-written `TestDoubles/` fakes, no mocking
  framework). Handlers are instantiated and called directly — true unit tests, pipeline
  behaviors are not under test here.
- **Naming**: namespace mirrors folder path; error codes `"<Entity>.<Reason>"`; permission
  codes `"<scope>:<resource>:<verb>"`/`"module:<name>"`; audit event types
  `"<module>.<subject>.<verb_past_tense>"`; domain entities are `sealed class` with private
  constructors + static `Create(...)` factories (rich domain model, not anemic).

**Existing feature modules**: `Features/Shared/` (AppUsers, Auth, Roles, Audit, WebAuthn — the
identity/RBAC/security foundation) and `Features/Inventory/` (Items, ItemCategories,
UnitsOfMeasure, Warehouses, WarehouseLocations, Ledger, Suppliers, PurchaseOrders,
GoodsReceipts — full procurement workflow, **the best reference implementation** for how a
large clinical module should be structured). No Billing/HR/Lab/Pharmacy/EMR features exist —
only reserved as `module:*` permission codes.

### Frontend (`frontend/`, Nx monorepo, Angular 22)

8 Nx projects: `his-shell` (SSO shell — login, launcher, admin/RBAC UI, self-service Security
page with MFA/passkeys/sessions), `his-shared` (the shared lib), `his-inventory` (fully built
domain app — the best reference implementation for a large feature app), and 5 module stub
apps (`his-emr`, `his-billing`, `his-pharmacy`, `his-lab`, `his-hr`) each containing only a
placeholder home page.

**`his-emr` already exists as a scaffolded, wired-up empty shell**: routing, `permissionGuard`
(gated on `module:emr`), `AppShellLayoutComponent`, environment config, nginx/dev-proxy mount
at `/emr/`, its own Jest config — all in place. Building the EMR means filling in this app, not
creating a new one.

Key conventions (all reusable):

- Angular 22, 100% standalone components, signals-first state (no NgRx), RxJS for HTTP,
  functional route guards, lazy-loaded routes (`loadComponent`), new `@if`/`@for` control flow.
- Custom hand-rolled UI kit in `his-shared/src/lib/ui/`: `gl-button`, `gl-input`
  (`ControlValueAccessor`), `gl-data-table` (generic, server-paged/sorted), `gl-skeleton`,
  `ToastService`, `ConfirmDialogService`. CSS-token design system (`tokens.scss`, dark-mode
  block scaffolded but unwired). No Material/PrimeNG/Tailwind.
- Layout: `AppShellLayoutComponent` (header + sidebar slot + content + toast/confirm
  containers), `AdminPageLayoutComponent`, `ErrorBoundaryComponent`.
- HTTP: `ApiClient` wrapper (typed get/post/put/patch/delete, auto base-URL prefix,
  idempotency-key support, GET-only retry) — feature services always go through it, never raw
  `HttpClient`. Interceptor chain: `correlationIdInterceptor → authInterceptor →
  errorInterceptor`, normalizing backend `ProblemDetails` into a uniform `AppError`.
- Auth: JWT access token in memory only, httpOnly refresh cookie + CSRF cookie, proactive +
  reactive refresh, permissions decoded from JWT claims client-side, `authGuard` +
  `permissionGuard`, cross-tab logout via `BroadcastChannel`.
- Pagination: both `PaginatedResponse<T>` (cursor) and `OffsetPagedResponse<T>` (offset) exist
  client-side, matching the two backend shapes.
- **Admin CRUD reference pattern** (`his-shell/app/pages/admin/`): `gl-admin-page-layout` →
  toolbar/create-toggle → reactive form (`FormBuilder.nonNullable.group`) → `gl-data-table`
  bound to signals → `AppError` handling → `ToastService` success feedback →
  `ConfirmDialogService` for destructive actions. This is the template for EMR list/detail
  screens.
- **his-inventory folder pattern** (best precedent for a large domain app): top-level domain
  folders directly under `app/` (`items/`, `warehouses/`, `ledger/`, ...), each bundling its
  own `.models.ts` + `.service.ts` + `.page.ts` files together.
- No i18n/RTL infrastructure exists at all — a decision point if Arabic UI is needed later
  (not assumed; will be flagged as a deferred product decision if/when it becomes relevant).
- Testing: Jest (`jest-preset-angular`, Nx `@nx/jest:jest`). Feature-level test coverage is
  essentially zero today across the whole frontend (only boilerplate smoke tests + one real
  unit-test file, `jwt.util.spec.ts`) — a gap to close incrementally as EMR features land, not
  a blocker inherited from elsewhere.

## 2. Reusable Components List

- Backend: `AuditableEntity`, `Result`/`Error`/`ErrorType`, `PagedResult`/`CursorPagedResult`,
  `ICommand`/`IQuery`/`IRequirePermission`/`ISkipTransaction`, full MediatR behavior pipeline,
  `IApplicationDbContext`, `IGenericRepository`/`IUnitOfWork`, `ISpecification`/
  `BaseSpecification`, `ResultExtensions.ToActionResult`, `[Idempotent]`, API versioning setup,
  `IAuditService`/`AuditEventTypes` (extend, don't replace), `IdentitySeeder` pattern (extend
  with `emr:*` permissions), Serilog/OpenTelemetry setup, xUnit + `SqliteInMemoryFixture` +
  `TestDoubles/` pattern.
- Frontend: `ApiClient`, interceptor chain, `AuthService`/guards/permission model, entire UI kit
  (`gl-button`, `gl-input`, `gl-data-table`, `gl-skeleton`, toast, confirm-dialog),
  `AppShellLayoutComponent`/`AdminPageLayoutComponent`, `PaginatedResponse`/
  `OffsetPagedResponse`, the admin CRUD page pattern, the `his-inventory` domain-app folder
  pattern, the `his-emr` app scaffold itself (routing/guard/layout/env/build already wired).

## 3. Missing Foundations List

Everything clinical is missing — by design, this is greenfield work per the spec. Specifically
not yet present anywhere in the codebase:

- Any `Patient`, `Encounter`, or clinical entity/table/schema.
- `emr:*` permission codes (only the `module:emr` gate exists).
- `EmrAuditEventTypes`-equivalent constants (or extension of the existing class).
- Any clinical UI component (`PatientHeader`, `Timeline`, `AnatomicalMap`, `VitalTrend`,
  `ProblemList`, `MedicationList`, `ResultTable`, `DocumentViewer`, `ClinicalNoteEditor`, etc.
  — spec §107).
- File/document storage abstraction (no storage service exists in `GreenLand.Infrastructure`
  today beyond email — needs Phase 15 design, not fabricated now).
- Terminology service infrastructure (ICD/SNOMED/LOINC — needs Phase 1 blueprint decision on
  how much to build now vs. stub as extension points per spec §71–72).
- i18n/RTL infrastructure (frontend) — flagged as a product decision, not silently built.

## 4. Conflicts / Risks

- **`GenericRepository` tracking bug** (documented above) — risk for EMR aggregates with rich
  object graphs (e.g. `Encounter` with child `Problem`/`Diagnosis` collections). Mitigation:
  favor direct `IApplicationDbContext` access with explicit tracking in EMR command handlers
  for aggregates with children, matching how query handlers already bypass the repository for
  reads; reserve `IGenericRepository` for simple, single-entity writes (e.g. `Patient` alone).
  Documented as decision #6 in `PROGRESS.md`; not silently inherited.
- **No storage abstraction exists yet** — spec §57 requires clinical assets be storage-agnostic
  from day one. Since Phase 2–14 don't need file storage, this is deferred to Phase 15 rather
  than guessed at now, avoiding a premature/wrong abstraction.
- **No terminology/coding infrastructure exists** — spec §71 requires SNOMED/ICD/LOINC-ready
  structured fields. Decision (Phase 1 blueprint): model `Code`/`CodeSystem`/`CodeSystemVersion`/
  `Display` as an owned value object (`ClinicalCode`) on every codeable field from Phase 2
  onward, without integrating an actual terminology server yet (no license/access decided —
  flagged, not fabricated).
- **No i18n/RTL exists** — low risk for Phase 2 (backend-first), becomes relevant at Phase 3
  (UI). Will be raised as a scoping question via the progress log if the user wants it in v1,
  otherwise EMR UI ships English-only initially, consistent with the rest of the frontend today
  (no regression, no scope invention).
- **`.NET 10` / `Angular 22`** are both very recent — no compatibility risk observed (existing
  Inventory module already proves the stack end-to-end), just noted for awareness.

## 5. Proposed EMR Architecture

See `PHASE_1_BLUEPRINT.md` for the full domain/entity/aggregate/permission design. Summary:
new `emr` Postgres schema; `Entities/Emr/*` in Domain; `Configurations/Emr/*` in Persistence;
`Features/Emr/<Feature>/...` in Application, structured identically to `Features/Inventory/`;
`Controllers/Emr/*Controller.cs` in API; `emr:<resource>:<verb>` permission codes seeded
alongside the existing `module:emr` gate; EMR UI built inside the existing `his-emr` Nx app
using `his-shared`'s services/UI kit/layout, following the `his-inventory` domain-folder
pattern for feature organization and the `his-shell` admin-page pattern for CRUD screens.

**Gate satisfied**: architecture understood, evidence-based, no implementation started before
this document and its sibling blueprint were written. Proceeding to Phase 1 (already drafted
alongside this document) then Phase 2 implementation.
