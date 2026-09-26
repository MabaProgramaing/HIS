# his-inventory initial bundle budget — 2026-09-12

The production build warned for every task since HIS-001: *"bundle initial exceeded maximum budget.
Budget 650.00 kB was not met by 14.35 kB with a total of 664.35 kB"*. HIS-027 measured what is in
that bundle; HIS-028 set the warning at the measured floor and split the route table.

## What the initial bundle is (measured with `--stats-json`, before HIS-028)

Initial = `main` 636.82 kB + `styles` 27.53 kB = **664.35 kB** raw (≈150 kB transfer).
`main` by origin:

| kB | Origin |
|---|---|
| 154.9 | `@angular/core` |
| 107.3 | `@primeuix/themes` — the full Aura preset (every component's tokens), via `GreenLandPreset = definePreset(Aura, …)` in his-shared |
| 83.9 | `@angular/router` |
| 63.3 | `primeng` — config/api/dom/base, plus **button** (13.3) pulled in by `ErrorBoundaryComponent` → `gl-button` in the app shell |
| 42.0 | `@angular/common` |
| 27.1 | `@primeuix/styles` (21.4 of it the button styles) |
| 21.4 | `rxjs` |
| 19.9 / 18.2 | `@primeuix/utils` / `@primeuix/styled` |
| 15.7 | `@angular/platform-browser` |
| 15.4 | `@ngx-translate/core` |
| 13.7 | `@noble/ed25519` + `@noble/hashes`, pulled by PrimeNG's `@primeui/license-manager` |
| **12.9** | **`app.routes.ts`** — the only inventory code of any size |
| 11.2 | his-shared (auth service, interceptors, error boundary) |
| 0.3 | `app.ts` / `app.config.ts` / `main.ts` |

Every feature route was already `loadComponent`; the 80 page chunks are lazy. Nothing eagerly imports
a page or a heavy provider. **The initial bundle is the shared platform floor**, and the same floor is
under every his-* app.

## What HIS-028 did

- `app.routes.ts` (80 entries, 12.9 kB in `main`) is now a table of 47 `loadChildren` entries, one per
  first URL segment, each pointing at `src/app/routes/<segment>.routes.ts`. Only the area a user
  actually visits is loaded. Sizes before/after are in the HIS-028 LOG entry.
- `project.json`: initial `maximumWarning` **650 kB → 720 kB**; `maximumError` unchanged at 1 MB.
  The 650 was never derived from anything; 720 sits ~8 % above the measured floor, so a genuine
  regression (a page imported eagerly, a provider added to `app.config.ts`) still warns.

## Two shared-code options, for a later and verifiable pass

Both change his-shared, i.e. all eight apps, and neither can be verified without running them:

1. **Assemble the theme preset from per-component modules.** `@primeuix/themes/aura/<component>`
   modules exist individually; a preset built from `aura/base` plus only the components the estate
   uses would drop the unused token sets (today in `main`: galleria, treetable, cascadeselect,
   megamenu, treeselect, listbox, …), roughly 40–60 kB raw. Needs a list of every PrimeNG component
   used across the eight apps, and a browser pass on each.
2. **Keep `ErrorBoundaryComponent` off PrimeNG's button.** ~45 kB raw (button + its styles + its
   tokens) for one "Retry" control on an error screen. Smaller blast radius, still shared.
