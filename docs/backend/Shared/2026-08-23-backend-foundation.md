# Backend foundation — 2026-08-23

## What was built

Scaffolded the full production-grade backend foundation for GreenLand HIS on **.NET 10** (not 8 — the
machine only has the .NET 10 SDK, and the user confirmed to target 10). Clean Architecture + CQRS,
one AppUser entity taken end-to-end (Command → Validation → Transaction → Repository → SaveChanges →
Domain Event → Response) to prove the pipeline actually works, plus the Auth/SSO endpoints needed by
the separate Angular SSO frontend work (login/refresh/logout/CSRF), since that was requested in the
same session and depends on this foundation.

No business-module entities (EMR/Billing/Pharmacy/Lab/Inventory/HR) were scaffolded — foundation only,
as instructed.

## Architecture

- `GreenLand.Domain` — `AuditableEntity` base (Guid v7 via `Guid.CreateVersion7()`, audit fields, soft
  delete fields, domain events collection), `ValueObject` base, `Money`/`PersonName`/`ContactInfo` VOs,
  `AppUser` and `RefreshToken` entities (Shared module).
- `GreenLand.Application` — MediatR pipeline behaviors in order:
  `ExceptionHandling → Logging → Validation → Authorization → Transaction → Performance`.
  `Result`/`Result<T>` pattern throughout (no exceptions for expected failures). `ICommand`/`IQuery`
  marker interfaces constrained to `Result`. Specification pattern (`ISpecification<T>`,
  `BaseSpecification<T>`, `SpecificationEvaluator<T>`) + `IGenericRepository<T>` supporting both
  offset and keyset pagination. `IUnitOfWork.ExecuteInTransactionAsync` wraps command execution in a
  transaction *inside* the Npgsql execution strategy (required — see Gotchas below).
- `GreenLand.Persistence` — EF Core 10 + Npgsql, `IEntityTypeConfiguration<T>` per entity, global
  soft-delete query filter applied to every `AuditableEntity` type via reflection, `SaveChangesInterceptor`
  pair: one for audit fields + soft-delete + RowVersion stamping, one that dispatches domain events
  *after* `SavedChangesAsync` (not before) by wrapping them as `DomainEventNotification<T>` and
  publishing via MediatR.
- `GreenLand.Infrastructure` — `GenericRepository<T>`, `UnitOfWork`, Redis-backed `ICacheService`
  (`RemoveByPrefixAsync` uses `IConnectionMultiplexer.GetServer().KeysAsync` for real prefix scans, not
  a stub), `CurrentUserService` (JWT claims), `DateTimeProvider`.
- `GreenLand.Identity` — JWT access tokens + opaque refresh tokens (SHA-256 hashed at rest), permission
  claims embedded as `permission: module:<code>` per module the user has access to.
- `GreenLand.API` — controllers, global `IExceptionHandler` → RFC 7807 ProblemDetails, API versioning
  (v1), rate limiting, response compression, health checks (`/health/live`, `/health/ready` — DB +
  Redis), Hangfire (Postgres storage), OpenTelemetry (console exporter), Serilog structured logging,
  `[Idempotent]` action filter (Redis-cached response replay keyed by `Idempotency-Key` header).

## Scope decision: no full RBAC yet

The task asked for permission-based authorization and the SSO app-launcher needs to know which module
tiles a user can open, but building a full `Role`/`Permission`/`RolePermission` schema is a bigger
product decision than "foundation only" covers. Instead, `AppUser` carries a simple
`ModuleAccess: IReadOnlyCollection<string>` (e.g. `["shell","emr","billing"]`), stored as a
comma-joined string column (avoided Postgres array-type mapping uncertainty with `IReadOnlyCollection<string>`
+ Npgsql). This flows into JWT `permission` claims as `module:emr` etc., which `AuthorizationBehavior`
and the future Angular `PermissionGuard` can check. Revisit with a real Role/Permission schema when the
first business module needs finer-grained permissions than "can open this app".

## Gotchas hit and fixed during real verification (not just "code looks right")

1. **DI lifetime mismatch**: `AuditableEntitySaveChangesInterceptor` was registered `Singleton` but
   depends on the scoped `ICurrentUserService` — app failed to start. Fixed by registering the
   interceptors `Scoped`.
2. **`EnableRetryOnFailure` + manual `BeginTransactionAsync` don't compose.** Npgsql's retrying
   execution strategy refuses to run inside a user-initiated transaction unless the whole thing is
   wrapped in `Database.CreateExecutionStrategy().ExecuteAsync(...)`. Redesigned
   `IUnitOfWork.ExecuteInTransactionAsync<TResult>` to do exactly that, and `TransactionBehavior` now
   calls it instead of separate Begin/Commit/Rollback calls.
3. **`RowVersion: byte[]` + `.IsRowVersion()` doesn't work on Postgres** — `IsRowVersion()` assumes a
   SQL-Server-style store-generated rowversion column, which Postgres has no equivalent of (its native
   analogue, `xmin`, is a `uint`, not a `byte[]`, so keeping the spec's `byte[]` type meant it couldn't
   map directly to `xmin`). Fixed by using `.IsConcurrencyToken()` instead and having
   `AuditableEntitySaveChangesInterceptor` stamp a fresh `Guid.NewGuid().ToByteArray()` into
   `RowVersion` on every Added/Modified/soft-deleted entity.
4. Missing `ValueComparer` on the `ModuleAccess` collection value converter (EF warning, would have
   caused change-tracking to miss mutations) — added one.

## Local dev environment

PostgreSQL 17 and a Redis-compatible server were not installed on this machine. Installed via
`winget`: `PostgreSQL.PostgreSQL.17` (service `postgresql-x64-17`, superuser `postgres`/`postgres`,
port 5432) and, after Memurai's MSI repeatedly failed with `SFXCA: Failed to create temp directory`
(access-denied on a custom-action temp extraction, unrelated to this project), fell back to
`Redis.Redis` (the old MSOpenTech Windows port, service `Redis`, port 6379) — works fine for local dev,
would not choose it for production. Database `greenland_his` created manually since the installer only
creates the default `postgres` DB.

## Verified end-to-end (real requests against the real local Postgres + Redis, not assumed from reading code)

- `POST /api/v1/app-users` → `201` with a real inserted row → `GET /api/v1/app-users/{id}` returns the
  lean projected DTO including `moduleAccess`.
- `AppUserCreatedDomainEvent` fires after commit and its handler (cache invalidation) runs — confirmed
  in logs.
- `POST /api/v1/auth/login` sets `refreshToken` (HttpOnly) + `XSRF-TOKEN` cookies and returns a JWT
  with `permission: module:*` claims.
- `POST /api/v1/auth/refresh`: rejected without the `X-XSRF-TOKEN` header (CSRF enforced); rejected on
  a reused/already-rotated refresh token (rotation + reuse detection works); succeeds with the correct
  cookie + header and rotates both.
- `POST /api/v1/auth/logout` revokes the refresh token server-side; a subsequent refresh attempt with
  the same (now-logged-out) token is rejected — proves true single-logout, not just a client-side
  cookie clear.
- `Idempotency-Key` header: identical retried `POST` returns the same `id`, not a duplicate/conflict.
- `/health/live` and `/health/ready` both `Healthy` (ready checks DB + Redis for real).

All test data (users, refresh tokens) created during verification was deleted from the database
afterward.

## Not yet done

This session also received a large separate ask for a full Angular SSO frontend (`his-shared` library +
`his-shell` + 6 module apps, Nx monorepo, cross-tab logout, etc.) — that's the next phase, tracked
separately, and depends on the `/api/v1/auth/*` endpoints documented above.
