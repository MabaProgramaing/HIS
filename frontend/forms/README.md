# @greenland/forms

A reusable, independently consumable PrimeNG-based field library and (from Phase 2 onward) a
Dynamic Form Framework built on top of it. Deliberately decoupled from `his-shared` -- this is a
standalone product meant to be adopted across future projects, not a HIS-specific component.

Full architecture: [docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md](../../docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md).

## Status

**Phases 1-4 done**: contracts + standalone fields, the engine + presentations, rules/validation/
data-sources, and nested collections + the submission pipeline.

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

Phase 4:
- `contracts/collection` -- `ArrayFieldDefinition` (`kind: 'array'`, the only new property
  distinguishing it from a plain `FieldDefinition` -- an existing definition has no `kind` at all,
  so nothing from Phases 1-3 had to change) + `ArrayItem` (a row's `FormGroup` paired with a
  STABLE id that survives reorder/add/remove -- never the row's array index, which remaps the
  instant anything shifts). `FormDefinition.fields` is now `readonly FormFieldEntry[]`
  (`FieldDefinition | ArrayFieldDefinition`).
- `dynamic-form/collections/item-identity` -- `generateItemId()`.
- `dynamic-form/collections/form-array` -- `createArrayFieldState()` (owns one repeatable
  section's rows: a reactive `items` list + a real kept-in-sync `FormArray`; `addItem`/
  `removeItem`/`moveItem` only ever splice the `items` array, NEVER rebuild an existing row's
  `FormGroup`, so its validators/dirty-state survive every reorder) + `getArrayFieldState()`/
  `registerArrayFieldState()` (a `WeakMap` keyed by the `FormArray` control itself, so
  `buildFormGroup`'s return type stays a plain `FormGroup` -- every Phase 1-3 caller keeps working
  unchanged; look up a field's `ArrayFieldState` via `getArrayFieldState(form.get(key) as
  FormArray)`).
- `buildFormGroup` extended to build a real `FormArray` for an `ArrayFieldDefinition`, passing
  ITSELF as the row-group factory (dependency inversion, so `collections/form-array` never
  imports `control-tree-factory` back) -- which means a row can itself contain another array
  field (nested collections) for free.
- `contracts/action` -- `FormAction`/`FormActionContext` (deliberately NOT a `FormInstanceHandle`
  -- `public-api` depends on `dynamic-form`, never the reverse; a `FormInstanceHandle` happens to
  satisfy `FormActionContext` structurally anyway, so no adapter is needed in practice).
- `dynamic-form/actions/action-dispatcher` -- `createActionDispatcher()`.
- `dynamic-form/actions/{save,cancel,reset}` -- the 3 built-in actions. Cancel and Reset are
  mechanically identical right now (both call `context.reset()`) but are deliberately separate
  action TYPES, so a host can tell them apart (e.g. confirm before Cancel, not before Reset)
  without this module knowing or caring why.
- `contracts/submission` -- `SubmissionTransport` (accepts an `Observable` or a `Promise`, host-
  injected, never knows about HTTP/endpoints itself) + `SubmissionResult`.
- `dynamic-form/submission/pre-submit-validation` -- `isFormSubmittable()` (marks all touched,
  reports validity).
- `dynamic-form/submission/submission-coordinator` -- `submitForm()`: validate -> build the
  payload (the caller's `buildPayload`, typically `handle.value()` so it already went through
  the Phase 3 active-field-policy) -> transmit -> finalize ONLY on confirmed success. An invalid
  form or a rejecting transport returns `{ success: false }` and touches nothing else.
- `dynamic-form/submission/post-submit-finalization` -- `finalizeSubmission()` (marks the form
  pristine -- only ever called after a CONFIRMED success).

Phase 4 gate met (verified by test, including through `buildFormGroup`'s real `FormArray`
integration): nested/reordered arrays submit the correct values -- a row's data follows ITS OWN
identity through add/remove/reorder, never the position it happened to start at -- and a failed
submission preserves the form's state (values, dirty, array row order) exactly, ready to retry.

Not yet built (later phases, see the architecture doc's own ordering, section 10): the draft
subsystem (local-first autosave, recovery, server sync, conflict resolution). Also still deferred
from earlier phases: `autocomplete-field` doesn't yet consume `PagedFieldOptionSource` (Phase 3),
and there's no `<pf-repeatable-section>` rendering component yet for an `ArrayFieldDefinition` --
`DynamicFormComponent` builds and correctly manages its `FormArray`/`ArrayFieldState` but skips it
when rendering (both are field/engine-level UI work for whenever a real array-typed form is
needed, not core collection-management correctness, which IS built and tested).

## Running unit tests

Run `nx test forms` to execute the unit tests.
