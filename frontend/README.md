# GreenLand HIS -- Frontend

Nx monorepo: one Angular app per module (`his-shell`, `his-emr`, `his-billing`, `his-pharmacy`,
`his-lab`, `his-inventory`, `his-hr`, `his-workflow`) plus the shared library `his-shared` every
app builds on.

## Local development

Each app runs on its own port during `nx serve`, but SSO (the shared refresh-token cookie,
CSRF cookie, and cross-tab logout via `BroadcastChannel`) only works when every app is served
from the **same origin** -- exactly like production, where Nginx puts them all under
`his.greenland.com/<module>`. `tools/dev-proxy.mjs` reproduces that locally by unifying
everything under `http://localhost:8090` (not the conventional 8080 -- kept free in case a local
machine already has something bound to it, e.g. Oracle's TNS listener).

```bash
npm run build:dev-all                 # builds every app with its dev environment + subpath baseHref

# in separate terminals:
npm run dev:serve:shell               # :4200
npm run dev:serve:emr                 # :4201
npm run dev:serve:billing             # :4202
# ...pharmacy/lab/inventory/hr the same way, as needed

npm run dev:proxy                     # :8090 -> unifies all of the above + the backend API
```

Then open `http://localhost:8090`. The backend (`../backend`) must be running on `:5080`.

For quick iteration on a single app without the proxy, `nx serve his-emr` still works, but that
app will be on its own origin and SSO against a session started elsewhere won't apply.

## UI conventions

- **PrimeNG everywhere.** No raw `<table>`, `<select>`, `<button>`, checkbox, or date input in
  templates -- use PrimeNG components (or the `gl-*` wrappers in `his-shared/src/lib/ui`, which
  wrap PrimeNG). Icons are PrimeIcons (`pi pi-*`), never emoji.
- **One sidebar menu.** Every module's nav renders through `gl-module-nav` from `his-shared`
  (items = label + PrimeIcons name + routerLink, optional `group` headings). Don't hand-roll nav
  markup.
- **Reference-data pickers are `gl-autocomplete`.** A searchable picker over master data (lots,
  serials, items, suppliers...) uses `gl-autocomplete` from `his-shared`, not a raw `p-autocomplete`:
  it carries the same label/hint/error chrome as `gl-input`/`gl-select`, forces selection by default,
  and only ever hands the form a selected object or `null` -- never the typed text, which is what the
  structured-data policy requires. The page answers `(queryChange)` by setting `[suggestions]`.
- **Page layout comes from the shared grid system.** `his-shared/src/lib/ui/styles/layout.scss`
  holds the layout mixins every page is built from (`page`, `page-header`, `sidebar-grid`,
  `form-row`, `form-stack`, `card-header`, `empty-state`, table-cell helpers...), and
  `forms.scss` the form-control ones. Page SCSS keeps its BEM class names and `@include`s the
  shape instead of restating it:

  ```scss
  @use '../../../../his-shared/src/lib/ui/styles/layout.scss' as layout;

  .my-page { @include layout.page; }
  .my-page__header { @include layout.page-header; }
  .my-page__grid { @include layout.sidebar-grid; }
  ```

  Add a new mixin there when a layout shape repeats across pages; don't copy rule blocks between
  page files.

## Verifying the SSO loop for real

`npm run e2e:sso` drives a real headless Chromium browser (Playwright) through the full loop:
login from `his-shell` -> open `his-emr` directly in a new tab already authenticated -> reload
persists the session -> open `his-billing` in another tab -> log out from `his-emr` -> confirm
`his-billing` gets logged out automatically via the cross-tab broadcast, and that the backend
actually rejects a refresh attempt with the old token afterward (not just a client-side redirect).
Requires the proxy, all three of those apps, and the backend to be running first.
