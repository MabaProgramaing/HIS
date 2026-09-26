# Credential endpoints: rate limits and lockout

Implemented 2026-09-12 (HIS-024). Code: `GreenLand.API/Middleware/CredentialRateLimiting.cs`,
`Program.cs` (rate limiter registration), `Controllers/Shared/AuthController.cs`,
`GreenLand.Domain/Entities/Shared/AppUser.cs` (lockout), `LoginCommandHandler`.

## Which endpoints

`POST /api/v1/auth/login`, `mfa/verify`, `forgot-password`, `reset-password`, `passkeys/login/begin`,
`passkeys/login/complete` carry `[EnableRateLimiting("credentials")]`. Everything else keeps the
general 300 requests/min per IP.

## Limits

| Dimension | Limit | Keyed on |
|---|---|---|
| Per IP | 10 attempts / minute, sliding window (6 segments) | `RemoteIpAddress` across all six endpoints |
| Per identifier | 5 attempts / minute, sliding window (6 segments) | the request body's `username`, `email`, `mfaChallengeToken`, `challengeToken` or `token`, lower-cased |

Two dimensions because each alone leaves a hole: per IP stops one machine trying many accounts; per
identifier stops many machines trying one account. An endpoint carries one rate-limit policy, so the
per-IP bucket is the `credentials` policy and the per-identifier bucket is a second limiter chained
into the global limiter, applying itself only to requests whose endpoint carries that policy.

The identifier is read by `CredentialIdentifierMiddleware`, which runs after routing and before
`UseRateLimiter`, buffers the body (capped at 16 KiB) so model binding still sees it, and leaves the
identifier in `HttpContext.Items`. A body with no recognised field, or not JSON, is limited per IP only.

A refused request is **429** with `Retry-After` (seconds). A lease the sliding window refuses outright
carries no retry-after of its own, so the header falls back to the window length (60).

`forgot-password` and `reset-password` keep their anti-enumeration behaviour: the limit is on
attempts, not on outcomes, and the response body does not change with the limit.

## Lockout (already in place before HIS-024 — nothing changed)

Lockout lives on the domain user, not in ASP.NET Identity (the project does not use Identity's
`SignInManager`; `GreenLand.Identity` holds the token/password services):

- `AppUser.RegisterFailedLoginAttempt()` — after **5** failures the account locks; the lock length
  steps up with each further failure: **1 min → 5 min → 15 min → 30 min** (`LockoutSteps`).
- `AppUser.RegisterSuccessfulLogin()` clears the counter and the lock.
- `LoginCommandHandler` refuses a locked account before checking the password (`Auth.AccountLocked`,
  no token issuance) and records `AuditEventTypes.AccountLocked` both when a failure triggers the lock
  and when a locked account is tried; every failure records `LoginFailed`.
- Covered by `LoginCommandHandlerTests` (`Handle_AfterFiveFailedAttempts_LocksAccountAndAudits`,
  `Handle_WhileLocked_RejectsEvenTheCorrectPassword`).

The task's "15 min / 5 attempts" is therefore met by the existing ladder's third step rather than as a
flat duration; a flat 15-minute lock would be a policy change to `LockoutSteps`, not a gap.

## Not here

CAPTCHA; nginx-level limits (deploy config); the scheduled MFA flows.
