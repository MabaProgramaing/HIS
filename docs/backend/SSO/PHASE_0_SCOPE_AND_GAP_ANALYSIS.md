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

**Real gaps still open (not touched this session):**
1. **RBAC is a stand-in, not real.** `AppUser.ModuleAccess` is a flat string list (`"module:shell"` etc.), explicitly flagged in the entity's own doc comment as a placeholder "without committing to a Role/Permission schema." No Role/Permission/Group entities, no inheritance, no "why does this user have this permission" traceability (spec §27–30). This is the single biggest structural gap versus the spec and the natural next phase.
2. **No persisted audit trail.** Security events (login success/failure, lockout, token reuse, logout) are only in Serilog structured logs, not a queryable `SecurityEvent`/`AuditLog` table (spec §52–53). Fine for now given single-admin scale, but real gap once there's more than one administrator.
3. **No MFA / TOTP / passkeys** (spec §13–14). Currently password-only.
4. **No account states beyond `IsActive` boolean** (spec §19: `Locked`, `PendingVerification`, `Compromised`, etc. — lockout added this session uses `LockedUntil` directly on `AppUser` rather than a formal state machine, which is fine for now).
5. **Password hashing is PBKDF2 (ASP.NET Identity default), not Argon2id.** Not broken, just not the spec's preferred algorithm. Low priority.
6. **No test project exists in the backend at all.** No unit/integration tests for auth, lockout, or reuse detection — this session's verification was done manually against a live local Postgres instance (see below) precisely because there's no automated coverage to lean on. Establishing an xUnit test project is overdue infrastructure work, independent of SSO scope.
7. **User enumeration / account lockout messaging is a deliberate trade-off, not an oversight.** Login returns a distinct `Auth.AccountLocked` error (rather than folding it into the generic `Auth.InvalidCredentials`) to give real users useful feedback, matching common enterprise IdP practice (Okta, Entra). This does allow an attacker to infer that a locked username exists. Accepted as reasonable for an internal HIS; revisit if it ever needs public-internet-facing exposure with anonymous registration.

## 3. Verification performed (2026-08-23)

Per the standing verification rules: built the solution, applied the new EF migration (`AddLoginLockoutAndRefreshTokenFamily`) against the real local Postgres instance, ran the API locally, and exercised both fixes with live HTTP requests against two temporary test users:
- Confirmed 5 failed logins → 6th returns `Auth.AccountLocked`; correct password still rejected while locked.
- Confirmed a normal refresh rotates the token; replaying the old (already-rotated) token is rejected *and* revokes the newer token in the same family (full session kill on detected theft), with a `Refresh token reuse detected` warning in the logs.
- Test users and their refresh tokens were deleted after verification; no test data left behind.

## 4. Suggested next phase

Given the gaps above, the highest-value next slice (matching spec Phase 7 — Authorization) is replacing `AppUser.ModuleAccess` with real Role/Permission entities and wiring `AuthorizationBehavior` to check permissions instead of raw module-code strings. This is a schema-changing, cross-cutting piece of work and should be scoped as its own session rather than folded into this one.
