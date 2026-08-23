# Frontend SSO + monorepo foundation -- 2026-08-23

## What was built

An Nx monorepo (`frontend/`) with one Angular 22 app per module (`his-shell`, `his-emr`,
`his-billing`, `his-pharmacy`, `his-lab`, `his-inventory`, `his-hr`) and a shared buildable
library (`his-shared`, `@greenland/his-shared`) every app consumes for auth, HTTP, config, UI kit,
logging, and layout. Standalone components, signals, strict TypeScript, Jest, ESLint/Prettier
inherited from one root config. Real SSO against the backend built earlier this session
(`/api/v1/auth/login|refresh|logout`).

## Why Nx (not a plain Angular CLI multi-project workspace)

Seven apps sharing one library, wanting consistent build/lint/test config without duplicating it
seven times, and wanting incremental/cached builds -- that's exactly Nx's core use case. Angular
CLI's multi-project workspace can host multiple apps too, but has no build cache, no
affected-project detection, and no enforced module boundaries; for this shape of repo Nx removes
real duplication, not just adds tooling for its own sake.

## Why Jest (not Karma)

Nx 23's Angular generators actually default to Vitest now (see gotcha #1 below), but the user
explicitly asked to choose between Jest and Karma. Jest was picked: no real browser/Chrome-headless
requirement, faster, and it's what Nx's Jest executor is built around.

## his-shared contents

- **Auth**: `AuthService` (signals: `currentUser`, `isAuthenticated`; login/logout/bootstrap/
  ensureFreshToken), `authInterceptor` (attaches bearer token, queues concurrent 401s behind one
  shared refresh call and retries), `authGuard` / `permissionGuard` (route-level, the latter checks
  `route.data['permission']` against the JWT's `permission` claims), `AuthBroadcastService`
  (BroadcastChannel primary, localStorage `storage`-event fallback, for cross-tab logout).
- **HTTP**: `ApiClient` (typed wrapper, GETs get exponential-backoff retry, writes never do),
  `errorInterceptor` (RFC 7807 ProblemDetails -> `AppError`), `correlationIdInterceptor` (stamps
  `X-Correlation-Id`; see the scope note below).
- **Config**: `ApiConfigService` reading a per-app `GREENLAND_APP_CONFIG` token, sourced from each
  app's own `environment.ts` -- `provideGreenLandShared(environment)` wires all of this plus the
  interceptor chain and the global error handler in one call from each app's `app.config.ts`.
- **UI kit**: `gl-button`, `gl-input` (ControlValueAccessor), `gl-data-table` (server-side paging/
  sorting -- it never slices data itself, it emits `pageChange`/`sortChange` and expects the caller
  to refetch), `gl-toast` + service, `gl-confirm-dialog` + service, `gl-skeleton`, design tokens in
  `ui/styles/tokens.scss` (CSS custom properties, light/dark via `[data-theme]`).
- **Logging**: `ErrorLoggerService` + `GlobalErrorHandler` (catches uncaught exceptions app-wide);
  see the scope note below for what's real vs. deferred here.
- **Layout**: `AppShellLayoutComponent` (header with app-switcher back to `his-shell`, sidebar nav
  slot, hosts the toast/confirm-dialog containers) and `ErrorBoundaryComponent` (wraps
  `<router-outlet>` in each app's root; swaps to a "something went wrong, reload" fallback instead
  of a blank screen when `GlobalErrorHandler` catches something).

## Scope notes (explicit, not silently skipped)

- **`/client-errors` endpoint doesn't exist yet.** `ErrorLoggerService` genuinely POSTs there in
  production builds; in dev it logs to console instead so nothing silently vanishes. Add the
  backend endpoint before relying on this in a real deployment.
- **Correlation ID is a plain `X-Correlation-Id: <uuid>` header, not a W3C `traceparent`.** True
  distributed-trace propagation into the OpenTelemetry spans already wired server-side would need
  hand-rolling a valid `traceparent` client-side (no OTel Web SDK was added -- that's a heavier
  dependency this foundation didn't need yet). What's here is real and useful for correlating
  client errors to backend logs; it's just not fused into the trace graph.
- **No Role/Permission schema.** Same call the backend foundation made: `permissionGuard` checks
  against the JWT's `module:<code>` claims (backed by `AppUser.ModuleAccess`), not a real RBAC
  table. Revisit together when the first module needs finer-grained permissions.

## Gotchas hit and fixed during real verification

1. **`create-nx-workspace@latest` with `--preset=angular-monorepo` no longer behaves like the old
   flag-driven generator.** Nx 23 remapped it to a fixed downloadable template (`nrwl/angular-
   template`) that ignored most flags and shipped its own unwanted demo apps (`shop`, `api`) on
   Vitest. Fixed by using the empty `--preset=ts` template instead and adding `@nx/angular` +
   generating every app/library explicitly with full flag control.
2. **`@nx/angular` refused to init**: "doesn't support the existing TypeScript setup" -- the empty
   preset's `tsconfig.base.json` used `"composite": true` (TS project references), which Angular's
   build tooling doesn't support. Fixed by using a normal non-composite base tsconfig.
3. **`baseUrl` is deprecated in TS 6** (used by this workspace) and failed the build outright.
   Removed it; path mapping alone (no `baseUrl`) works fine with `moduleResolution: "bundler"`.
4. **`his-shared:build` failed with "Cannot find module 'ng-packagr'"** -- the library generator
   was run with `--skipPackageJson=true` (meant to avoid churn from the app generators), which also
   skipped installing `ng-packagr`. Installed it explicitly.
5. **A real race condition, not a typo**: `authGuard` and `permissionGuard` on the same route each
   independently called `bootstrap()`, firing two concurrent `/auth/refresh` calls. The first
   rotated the refresh token server-side; the second arrived with the now-stale token and got
   rejected, logging the user straight back out. Caught by the actual browser E2E run (a 200 then a
   401 in the network log), not by reading the code. Fixed by routing `bootstrap()` through the same
   in-flight-request dedup (`ensureFreshToken()`) the 401-retry interceptor already used.
6. **Static asset 404s (MIME-type errors) when proxying a module app under its production
   sub-path locally.** Each app's `baseHref` (`/emr/`, `/billing/`, ...) makes the *browser* request
   `/emr/main.js`, but the static file server for that app serves files at its own root. Nginx would
   solve this with an `alias`; the local dev proxy needed the equivalent -- strip the module prefix
   before forwarding to that app's static server (never strip `/api`, since the backend's own routes
   already include it).

## Verified end-to-end (real browser, real backend, not "the code compiles")

`his-shared` and all 7 apps: `nx run-many --target=build --all` succeeds, `--target=test` (Jest,
including a real `jwt.util.spec.ts` round-trip test in `his-shared`, not a placeholder) passes,
`--target=lint` passes clean.

Then, with a real local reverse proxy (`tools/dev-proxy.mjs`) unifying `his-shell` (:4200),
`his-emr` (:4201), `his-billing` (:4202), and the backend under `http://localhost:8080` -- the same
topology Nginx gives in production -- a real headless-Chromium Playwright run
(`tools/sso-e2e.mjs`) drove the actual required loop:

1. Unauthenticated visit to `/` redirects to `/login`.
2. Login from `his-shell` succeeds; the launcher renders EMR and Billing tiles (driven by the
   logged-in user's `moduleAccess`, not hardcoded).
3. Opening `his-emr` directly in a brand-new tab (no prior navigation through the shell)
   authenticates silently via the shared cookie -- no second login screen.
4. Reloading `his-emr` keeps the session (cookie-backed, survives a hard reload).
5. Opening `his-billing` in a third tab also authenticates silently.
6. Logging out from `his-emr` redirects it to `/login`.
7. **`his-billing`, untouched in its own tab, gets redirected to `/login` on its own** via the
   `BroadcastChannel` cross-tab logout -- proving the mechanism, not just the code path.
8. Attempting `/auth/refresh` with the old (logged-out) session afterward returns `401` --
   confirming the backend actually revoked the session server-side, not just that the client forgot
   its token.

All test data (the one seeded AppUser) was deleted from the database afterward, and every local dev
process spun up for the test (proxy, 3 static servers, backend) was stopped.
