# HR Module — Module-Wide Visual Redesign

**Date:** 2026-08-30

## What changed

A full visual redesign of the `his-hr` Angular app, plus a new UX rule: creating or
editing a record with **few fields** now opens as a dialog (`gl-form-dialog`) instead of
navigating to a separate page; records with **many fields**, repeatable line-items, or
multi-tab/effective-dated sub-flows keep their own page.

### Design system (shared, cascades to ~90 screens)

- `his-shared/src/lib/ui/styles/tokens.scss` — refreshed color/spacing/radius/shadow/
  transition/typography tokens (light + dark).
- `his-shared/src/lib/theme/greenland-preset.ts` — PrimeNG `definePreset` component
  overrides (button, tabs, dialog, datatable, tag, inputtext, select) so PrimeNG controls
  match the token set.
- `his-shared/src/lib/ui/styles/layout.scss` — new `card` mixin; polished `page-header`,
  `card-title`, `toggle-label`, `clickable-row`.
- `his-shared/src/lib/ui/form-dialog/form-dialog.component.ts` (new) — `gl-form-dialog`:
  a standard header/body/footer dialog shell (Cancel/Save, `[saving]`, `[saveDisabled]`).
- 27 pages' duplicated `__card` blocks converted to `@include layout.card`.
- Sidebar nav (`hr-nav.component.scss`) restyled: active-link shadow, grouped section
  titles, icon color transitions.

### Dialog conversions (create/edit moved off a separate page)

Organizations, Cost Centers, Workforce Establishments, Staffing Standards, Work
Authorizations (create only — its edit view is a version-history/renewal flow and stays a
page), Biometric Devices. Each dropped its `-form.page.ts`/`.scss` and the corresponding
`/new` and (where applicable) `/:id` routes in `app.routes.ts`.

Screens deliberately kept as full pages after re-checking every remaining `-form.page.ts`
route: Facilities, Org Units (parent history + head assignment), Jobs, Positions,
Contracts, Onboarding Templates, Requisitions, Candidates, Credentials (version history),
Surveys (repeatable question array), Business Rules (repeatable action array + condition
builder) — all either exceed the few-fields threshold or have structure a flat dialog
can't represent.

### Real pre-existing bugs found and fixed along the way

Several `*.page.ts` templates applied a CSS class to a native `<select>` or `<table>`
that had **zero matching rule** anywhere in the resolved stylesheet chain — the browser's
unstyled default widget was rendering in an otherwise fully themed screen. Root-caused via
a systematic audit (every native `<select>`/`<table>`/`<input>`/`<textarea>` across all
~154 page files, resolved against each component's `styleUrl` chain) and fixed by adding
the missing `select-control`/table rules to the shared stylesheet each screen already
points at, so the fix cascades to every screen on that file:

| Orphaned class | Fixed in | Screens affected |
|---|---|---|
| `.master-data-page__select` / `__table` | `privileges/privileges.page.scss`, `privileges/privilege-request-detail.page.scss`, `public-holidays/public-holidays.page.scss` | ESS, MSS, Committees, Business Rules, HR Tickets, Employee Assets, Offboarding Cases, Resignation Requests, Compliance Exceptions, Notifications, Survey detail, Roster Requirements, Multi-Hospital Settings (partial) |
| `.contract-list__select` / `__table` | `requisitions/requisition-list.page.scss` | Credentials list, Surveys list, Work Authorizations list |
| `.we-list__select` / `__table` | `workforce-establishments/workforce-establishment-list.page.scss` | Workload Assessments list, Required Staffing detail |
| `.employee-hire__select` | `employees/employee-hire.page.scss` | Employee Rehire |
| `.template-form__select` | `onboarding/onboarding-template-form.page.scss` | Survey form |
| `.contract-form__select` | `privileges/privilege-request-detail.page.scss` | Business Rule form |

Same root cause, same fix pattern as the Staffing Standards native `<select>`/`<table>`
bug found earlier in this effort (that one was fixed by converting to PrimeNG `p-select`/
`p-table` instead, since that screen was already being touched for its dialog conversion).

## Verification

- `nx run his-hr:build:development` — clean after every batch of changes (only
  pre-existing, unrelated `NG8102` warnings in payroll-bank-payments/payslips).
- `nx run his-hr:lint` — clean.
- Live-verified against the real API (Playwright, logged in as the seeded dev admin):
  Organizations/Cost Centers/Workforce Establishments/Staffing Standards/Work
  Authorizations/Biometric Devices dialogs open, submit, and close correctly; the six
  orphaned-class fixes confirmed both visually (screenshots) and via
  `getComputedStyle` on the live page.
