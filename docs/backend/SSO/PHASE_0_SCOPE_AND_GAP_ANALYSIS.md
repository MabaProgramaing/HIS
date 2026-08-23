# SSO / IAM — Phase 0: Scope Decision, Current-State Audit, Backlog

Companion to [SSO_MASTER_SPEC.md](./SSO_MASTER_SPEC.md). That document is a maximalist reference spec (Okta/Entra-ID-class, multi-tenant SaaS IdP). This document records the scope decision actually adopted for GreenLand HIS and tracks progress against it. Read this file first before picking up SSO work in a new session.

## 1. Scope decision (2026-08-23)

GreenLand HIS is a single-tenant hospital system with six internal module apps (shell, emr, billing, hr, inventory, lab, pharmacy) — not a multi-tenant SaaS product with external customers.

**Decision:** build an internal-grade IAM foundation for GreenLand HIS: standards-based auth (OAuth2/OIDC-style flows, PKCE, BFF cookie model), MFA, passkeys, RBAC/ABAC, sessions, audit — applied single-tenant. Treat `SSO_MASTER_SPEC.md`'s multi-tenancy, SAML federation broker, SCIM, custom domains, and HSM/KMS integration as a long-term reference, **not** a near-term checklist. Build those only when a real external tenant/customer requirement appears.

This avoids over-engineering a one-customer product with SaaS-grade multi-tenancy machinery it doesn't need yet, while keeping the security-critical protocol/session/token principles (non-negotiable principles in spec §111) as the real bar.

## 2. Current-state audit (as of 2026-08-23)

The existing foundation (`GreenLand.Identity`, `Features/Shared/Auth`, `Features/Shared/AppUsers`) already implements a meaningful slice of Phase 1–5 of the master spec:

**Already in place:**
- Username/password auth with ASP.NET Identity's `PasswordHasher` (PBKDF2, not Argon2id — acceptable, not urgent to change).
- JWT access tokens (HMAC-SHA256), short-lived, with `sub`/`jti`/permission claims.
- BFF-style refresh token model: `HttpOnly` + `Secure` + `SameSite=Lax` cookie, scoped to `/api/v1/auth`, with a separate double-submit CSRF cookie (`XSRF-TOKEN` / `X-XSRF-TOKEN`) — this already matches spec §7's BFF security model closely.
- Refresh token rotation (old token revoked, new one issued, linked via `ReplacedByTokenHash`).
- Global + per-user rate limiting (fixed-window, IP/username partitioned) via `AddRateLimiter`.
- OpenTelemetry tracing/metrics, Serilog structured logging, health checks, Hangfire, Redis — solid ops foundation (spec §76–79).
- Idempotency support on mutating endpoints (`[Idempotent]`).
- Soft delete, optimistic concurrency (`RowVersion`), audit columns (`CreatedAt/By`, `UpdatedAt/By`) on all entities.

**Fixed in this session (2026-08-23):**
- **Refresh token reuse detection (spec §34/§36, non-negotiable principle #17) — was completely inert.** Rotated-away tokens were tracked (`ReplacedByTokenHash`) but replaying one just returned a generic "invalid token" with no special handling — a stolen-and-replayed token wasn't distinguished from an expired one, and the legitimate rotated session wasn't revoked. Added `RefreshToken.FamilyId` (shared across a rotation chain) and `WasRotatedAway`; `RefreshAccessTokenCommandHandler` now detects replay of an already-rotated token and revokes the entire token family. Verified live: replaying an old token invalidates both it and the newer token it was chained to.
- **Login brute-force / lockout (spec §17, §55, §96) — did not exist at all.** Added `AppUser.FailedLoginAttempts` / `LockedUntil` with progressive lockout (5 failures → 1/5/15/30 min escalating). Verified live: 6th failed attempt returns `Auth.AccountLocked`; correct password is still rejected while locked.
- **Found and fixed a real architectural bug while verifying the above:** `TransactionBehavior` wraps every MediatR command in a DB transaction and rolls it back whenever the handler returns a failure `Result`. Since a failed login *is* a failure `Result`, the failed-attempt counter increment (and, would-be, the reuse-detection family revocation) were being silently rolled back — the code looked correct but did nothing. This was only caught by testing against the real database, not by build/compile checks. Fixed by adding an `ISkipTransaction` marker interface that `LoginCommand` and `RefreshAccessTokenCommand` now implement, so their handlers commit security-relevant side effects even on a failure outcome. **Any future command whose handler must persist state on a failure path (audit trail entries, other security bookkeeping) needs the same marker** — this is a footgun worth remembering.

**Fixed in this session, part 2 (2026-08-23) — real RBAC (spec §27–30, Phase 7):**
- Replaced the `AppUser.ModuleAccess` flat string list entirely with real `Role`/`Permission` entities (`Roles`, `Permissions`, `RolePermissions`, `AppUserRoles` tables, EF skip-navigation many-to-many). `AppUser.EffectivePermissionCodes` is now the union of every permission granted by the user's assigned roles; `ModuleAccessCodes` derives the `module:*` subset for the SSO app launcher, keeping the frontend contract (`moduleAccess: string[]`) unchanged — no frontend changes needed.
- Permissions are a fixed, seeded catalog (one `module:<code>` permission per existing frontend app — shell/emr/billing/hr/inventory/lab/pharmacy), not creatable through the API — there's no evidence yet of a need for admins to invent arbitrary new permission codes, so that surface was deliberately not built. Roles ARE creatable/manageable through the API (`POST /api/v1/roles` with a set of existing permission codes).
- Added `IdentitySeeder` (`GreenLand.Persistence/Seed`), idempotent, runs on **every** startup in **every** environment (not just Development) — seeds the module permission catalog and a default `Administrator` role (all 7 module permissions) so the system is usable immediately after migrating.
- New endpoints: `POST /api/v1/roles`, `GET /api/v1/roles/{id}`, `POST /api/v1/app-users/{id}/roles` (assign), `DELETE /api/v1/app-users/{id}/roles/{roleId}` (remove). `CreateAppUserCommand` now takes `RoleNames` instead of raw `ModuleAccess` strings.
- **Found and fixed a second real EF Core bug while verifying:** `LoginCommandHandler` eager-loaded `Roles` (needed for JWT permission claims) on the *same* entity instance it later passed to `Update()` for lockout bookkeeping. `DbSet.Update()` on a detached graph with an eager-loaded many-to-many collection can't tell the join rows already exist, so EF tried to re-INSERT them — a `23505 duplicate key` crash on every successful/failed login once a user had any role. Live testing caught this immediately (500 on login); a build/compile check would not have. Fixed by never loading `Roles` on the instance passed to `Update()` — permission codes for the JWT are now fetched via a separate read-only projection (`IApplicationDbContext` query projected straight to `List<string>`, which EF never tracks) instead of via the entity's navigation property.

**Real gaps still open:**
1. **No persisted audit trail.** Security events (login success/failure, lockout, token reuse, logout, role assignment) are only in Serilog structured logs, not a queryable `SecurityEvent`/`AuditLog` table (spec §52–53). Fine for now given single-admin scale, but real gap once there's more than one administrator.
2. **No MFA / TOTP / passkeys** (spec §13–14). Currently password-only.
3. **No account states beyond `IsActive` boolean** (spec §19: `Locked`, `PendingVerification`, `Compromised`, etc. — lockout uses `LockedUntil` directly on `AppUser` rather than a formal state machine, which is fine for now).
4. **Password hashing is PBKDF2 (ASP.NET Identity default), not Argon2id.** Not broken, just not the spec's preferred algorithm. Low priority.
5. **No test project exists in the backend at all.** No unit/integration tests for auth, lockout, reuse detection, or RBAC — every fix in this session (including both EF Core bugs) was verified manually against a live local Postgres instance precisely because there's no automated coverage to lean on. Establishing an xUnit test project is overdue infrastructure work, independent of SSO scope, and would have caught both bugs found this session for free.
6. **User enumeration / account lockout messaging is a deliberate trade-off, not an oversight.** Login returns a distinct `Auth.AccountLocked` error (rather than folding it into the generic `Auth.InvalidCredentials`) to give real users useful feedback, matching common enterprise IdP practice (Okta, Entra). This does allow an attacker to infer that a locked username exists. Accepted as reasonable for an internal HIS; revisit if it ever needs public-internet-facing exposure with anonymous registration.
7. **No role deletion or permission-set editing on an existing role.** Roles can be created and assigned/removed on users, but not renamed, deleted, or have their permission set changed after creation. Add when a real admin workflow needs it.
8. **`AuthorizationBehavior`/`IRequirePermission` still has zero real callers.** The MediatR-pipeline permission check exists and now has real permission data to check against, but no command implements `IRequirePermission` yet — nothing actually enforces authorization beyond "is authenticated." Wiring this up (deciding which commands need which permission codes) is real, evidenced-but-undone work, not speculative.

## 3. Verification performed (2026-08-23)

Per the standing verification rules: built the solution, applied both new EF migrations (`AddLoginLockoutAndRefreshTokenFamily`, `AddRbacRolesAndPermissions`) against the real local Postgres instance, ran the API locally, and exercised every change with live HTTP requests against temporary test users/roles:
- Confirmed 5 failed logins → 6th returns `Auth.AccountLocked`; correct password still rejected while locked.
- Confirmed a normal refresh rotates the token; replaying the old (already-rotated) token is rejected *and* revokes the newer token in the same family (full session kill on detected theft), with a `Refresh token reuse detected` warning in the logs.
- Confirmed the seeder creates the 7 module permissions and the `Administrator` role (with all 7) on startup.
- Confirmed a user assigned a scoped custom role (`module:shell` + `module:emr` only) gets exactly `moduleAccess: ["shell","emr"]` and matching JWT `permission` claims on login *and* refresh — not the full set.
- Confirmed assigning a second role unions the permissions (7/7 modules); confirmed re-assigning the same role is a no-op (no crash); confirmed removing a role drops its permissions again; confirmed assigning/creating with an unknown role name returns a clean 404, not a crash.
- Confirmed lockout still works correctly after the `LoginCommandHandler` rewrite.
- All test users, the test role, and their refresh tokens were deleted after verification; only the seeded `Administrator` role and its 7 permissions remain (legitimate reference data, not test pollution).

## 4. Suggested next phase

The two biggest remaining structural gaps are the persisted audit trail (§52–53) and actually wiring `IRequirePermission` onto real commands now that permission data is meaningful — either is a reasonable next slice. MFA/passkeys (§13–14) is the next major *user-facing* capability gap once authorization enforcement catches up.
