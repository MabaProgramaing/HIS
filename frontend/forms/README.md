# @greenland/forms

A reusable, independently consumable PrimeNG-based field library and (from Phase 2 onward) a
Dynamic Form Framework built on top of it. Deliberately decoupled from `his-shared` -- this is a
standalone product meant to be adopted across future projects, not a HIS-specific component.

Full architecture: [docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md](../../docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md).

## Status

**Phase 1 (contracts + standalone fields) and Phase 2 (engine + presentations): done.**

Phase 1:
- `contracts/field` -- `FieldContract<TValue>`, `AsyncFieldContract<TValue>`.
- `contracts/value` -- `ValueAdapterContract`.
- `contracts/data-source` -- `FieldOptionSource`, `FieldOption` (the Phase 1 minimal shape; the
  richer paginated/lazy-loading/cancellable version lives under `dynamic-form/data-sources` once
  built, Phase 3).
- `fields/field-core` -- `BaseFieldComponent` (shared CVA + `label`/`required`/`errorMessage`
  inputs every field inherits), `FieldShellComponent` (shared label/control-slot/error layout),
  `FieldErrorComponent`, plus the small `field-state`/`accessibility` helpers both use.
- `fields/text-field` -- the canonical primitive field (no data source, no value adapter).
- `fields/autocomplete-field` -- the canonical async field: distinguishes control value (a
  selected option's `id`), display value (its `label`), and submission value (the same `id`),
  resolves a programmatically-set id back to its label via the injected `FieldOptionSource`, and
  never commits free-typed text as a value (structured-data policy).

Phase 2:
- `contracts/configuration` -- `FieldDefinition`/`FormDefinition` (a flat field list; nested
  groups/arrays are `collections`, Phase 4).
- `contracts/registry` -- `FieldRegistryEntry` (component + how a `FieldDefinition` maps onto its
  inputs).
- `contracts/state` -- `FormMode` (`'create' | 'edit' | 'view'`).
- `contracts/presentation` -- `FormPresentation` (`'dialog' | 'drawer' | 'page' | 'inline'`).
- `dynamic-form/registries/field-registry` -- `FieldRegistryService` (register/resolve by type
  key) + `provideDefaultFieldRegistrations()` (registers `text`/`autocomplete`).
- `dynamic-form/engine/control-tree-factory` -- `buildFormGroup()`.
- `dynamic-form/engine/orchestration` -- `DynamicFormComponent` (resolves a `FormDefinition`
  against a `FormGroup` through the registry) + `DynamicFieldHostComponent` (bridges a
  dynamically-created field's `ControlValueAccessor` to its `FormControl` by hand --
  `ngComponentOutletInputs` only sets `@Input()`s, it doesn't attach `[formControl]`'s own
  directive machinery to a dynamically-created component).
- `dynamic-form/layout/grid` -- `DynamicFormGridComponent`, a plain responsive grid that knows
  nothing about fields or forms.
- `dynamic-form/modes` -- `applyFormMode()` (View disables the whole control tree).
- `dynamic-form/state/form-state` -- `trackFormInstanceState()` (valid/dirty signals mirroring a
  `FormGroup`).
- `dynamic-form/presentations` -- `DialogPresentationComponent`/`DrawerPresentationComponent`/
  `PagePresentationComponent`/`InlinePresentationComponent` + `PresentationHostComponent` (switches
  between the 4; captures its projected content into one `<ng-template>` and passes that single
  `TemplateRef` down -- Angular only honours ONE unselected `<ng-content>` across sibling
  conditional branches, confirmed by a real test failure while building this).
- `public-api` -- `FormInstanceHandle` (the control surface: `form`/`mode`/`valid`/`dirty`/
  `setMode`/`value`/`reset`/`close`) + `FormService.open()` (builds the control tree, returns an
  isolated handle; owns lifecycle only, not UI).

Phase 2 gate met: the same `text-field`/`autocomplete-field` work identically whether used directly
(Phase 1) or rendered dynamically from a `FormDefinition` through `DynamicFormComponent`, in all 4
presentations.

Not yet built (later phases, see the architecture doc's own ordering, section 10): rules, full
validation, richer data-sources (pagination/lazy-loading/cancellation), nested
collections/submission, and the draft subsystem.

## Running unit tests

Run `nx test forms` to execute the unit tests.
