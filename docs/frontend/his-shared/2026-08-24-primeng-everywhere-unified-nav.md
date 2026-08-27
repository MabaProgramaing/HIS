# PrimeNG everywhere + unified module nav (2026-08-24)

## Goal

Two gaps closed across the whole frontend suite:

1. **No UI left that bypasses PrimeNG.** Every raw HTML control (`<table>`, `<select>`,
   `<input type="checkbox">`, `<input type="date">`, tab-strip `<button>`s, file input, raw
   logout buttons) was replaced with the PrimeNG equivalent or a shared `gl-*` wrapper that
   already wraps PrimeNG.
2. **One shared sidebar menu.** Every module used to hand-roll its own nav (emoji icons in
   inventory, bare links in EMR, `<p>` placeholders in billing/pharmacy/lab/hr, hand-rolled
   links in the shell). All of them now render the same shared component with PrimeIcons.

## New shared component: `gl-module-nav`

`his-shared/src/lib/layout/module-nav.component.ts` — takes
`ModuleNavItem[] { label, icon (PrimeIcons name), routerLink, exact? }` and renders the one
sidebar menu used by every module: same link anatomy, active state via `routerLinkActive`,
`pRipple`, PrimeIcons. Colors are driven by `--gl-module-nav-*` CSS custom properties so the
same component works on the shell's dark chrome (overridden in
`shell-sidebar-layout.component.scss`) and the modules' light sidebar (defaults).

Consumers:

- `his-shell` — `shell-sidebar-layout` (Launcher `pi-home`, Security `pi-lock`, Admin `pi-shield`)
- `his-emr` — `emr-nav` (Patients `pi-users`)
- `his-inventory` — `inventory-nav` (`pi-box`, `pi-tags`, `pi-warehouse`, `pi-truck`,
  `pi-shopping-cart`, `pi-chart-bar`)
- `his-billing` / `his-pharmacy` / `his-lab` / `his-hr` — home pages (Home `pi-home`),
  placeholder text replaced with `p-message`

## PrimeNG conversions

**Shared layouts**
- `app-shell-layout` header: `⌂` → `pi pi-home`, raw logout `<button>` → `p-button`
- `shell-sidebar-layout`: raw logout button → `p-button` (outlined secondary, re-skinned for
  dark chrome via `--p-button-outlined-secondary-*` token overrides)

**Inventory (was 0% PrimeNG in templates)**
- All raw `<table>`s → `p-table` (item list, master data ×2, suppliers, ledger, PO list/detail)
- Warehouse/location `<ul>` lists → `p-table` (warehouse table uses `selectionMode="single"` +
  `pSelectableRow` to keep the click-to-select-locations behavior)
- All `<select>`s → `p-select` (`optionLabel`/`optionValue`; item pickers get `[filter]`)
- All checkboxes → `p-checkbox [binary]`
- Master-data tab buttons → `p-tabs`/`p-tablist`/`p-tab`
- `status-badge` → `p-tag` (success/secondary)
- `empty-state` icon input now takes a PrimeIcons name instead of an emoji
- PO status text → `p-tag` with severity mapping

**EMR**
- Patient chart tab strip (raw buttons, had no styles at all) → `p-tabs [scrollable]`
- All `<input type="date">`/`type="time"` got `pInputText` (11 files). Deliberately NOT
  `p-datepicker`: the reactive forms hold `yyyy-MM-dd` strings end-to-end to the backend, and
  `pInputText` styles the native input without changing value semantics.
- Documents tab file input → `p-fileupload mode="basic"` with `customUpload`, cleared after a
  successful upload via `viewChild`

## Pre-existing breakage found and fixed

- **Jest could not load PrimeNG at all** in billing/pharmacy/lab/hr/shell/inventory: their
  `jest.config.cts` lacked `|@noble` in `transformIgnorePatterns` (emr/shared had it). Any
  spec touching PrimeNG died on `@noble/ed25519` ESM. Fixed in all six configs.
- That unmasked `his-shell` `app.spec.ts` failing for real: the shell App root renders
  `gl-toast-container`/`gl-confirm-dialog`, so the spec needs `MessageService` +
  `ConfirmationService` providers. Added.
- Three admin templates (role-detail, roles-list, users-list) failed
  `label-has-associated-control` — labels wrapping `p-checkbox` now carry `[for]` matching the
  `inputId`.

## Verification

`nx run-many` for **build**, **test**, and **lint** across all 8 projects: green.
Removed orphaned SCSS for the deleted raw tables/tabs/checkbox/list styles.
