# @greenland/forms

A reusable, independently consumable PrimeNG-based field library and (from Phase 2 onward) a
Dynamic Form Framework built on top of it. Deliberately decoupled from `his-shared` -- this is a
standalone product meant to be adopted across future projects, not a HIS-specific component.

Full architecture: [docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md](../../docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md).

## Status

**Phases 1-3 done**: contracts + standalone fields, the engine + presentations, and rules/
validation/data-sources.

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

Phase 3:
- `contracts/rule` -- `FieldRule` (visibility/required/disabled effects) + `FieldValueReaction`
  (a system-driven computed value, e.g. `fullName` from `firstName`+`lastName`).
- `contracts/configuration` extended -- `FieldDefinition.validators`/`asyncValidators`/
  `errorMessages`, `FormDefinition.groupValidators` (cross-field).
- `contracts/data-source` extended -- `PagedFieldOptionSource`/`FieldOptionPage` (an additive
  contract for a paginated API; not yet consumed by `autocomplete-field` itself -- that's a
  field-level change, wiring PrimeNG's own lazy-load/virtual-scroll support in, for whenever a
  real paginated-list field is actually needed).
- `dynamic-form/rules/dependency-tracking` -- `detectRuleCycles()` (thrown eagerly at setup, not
  left to recompute forever).
- `dynamic-form/rules/rule-evaluation` -- `evaluateFieldRules()` + `trackFieldRuleStates()` (the
  one place both the engine and `FormService` read a form's current rule-driven field states
  from, so rendering and the active payload never disagree on what's hidden).
- `dynamic-form/rules/value-reactions` -- `applyValueReactions()`.
- `dynamic-form/rules/availability` -- `applyResolvedFieldStates()` (combines mode + rule-resolved
  disabled/required/visible into each control's actual state -- a hidden field is always disabled
  too, which is what excludes it from the `FormGroup`'s overall validity) + `buildActivePayload()`
  (the explicit "Retain & Exclude" filter: a hidden field's value stays on the control, so it's
  never lost, but is excluded from what `FormInstanceHandle.value()` returns -- deliberately NOT
  relying on Angular's own disabled-value-filtering, since a field can be disabled for an
  unrelated reason without being hidden, and that value must still be included).
- `dynamic-form/validation/error-mapping` -- `resolveFieldErrorMessage()` (first error only,
  nothing shown until touched/dirty, `errorMessages` override, generic fallback) -- now wired into
  `DynamicFieldHostComponent`, closing a real Phase 2 gap where a dynamically-rendered field never
  displayed its own validation error at all.
- `dynamic-form/data-sources/request-cancellation` -- `withRequestCancellation()` (a newer search
  always wins over a still-in-flight older one, even if the older one resolves later).
- `FormService.open()`/`DynamicFormComponent` extended with `rules`/`valueReactions` inputs.

Phase 3 gate met: conditional payloads and async data remain correct through edit, reload and
field visibility changes (verified by test -- a field hidden/shown via a rule retains its value,
is excluded from/included back into the active payload exactly when expected, and never blocks
the form's overall validity while hidden).

**Real infinite-loop bug found and fixed while building this**: an `effect()` that READ a signal
(to dispose the previous value) and WROTE a new value to that SAME signal looped forever --
reading a signal inside an effect establishes a dependency on it regardless of why, so writing to
it from within the same effect re-triggers itself endlessly. Confirmed by an actual hanging test
(a jest worker had to be killed). Fixed by moving the "read the old value to dispose it" step to a
plain (non-signal) field, so only code OUTSIDE that effect reads the signal reactively.

Not yet built (later phases, see the architecture doc's own ordering, section 10): nested
collections (`FormGroup`/`FormArray`/repeatable sections), the submission pipeline, and the draft
subsystem.

## Running unit tests

Run `nx test forms` to execute the unit tests.
