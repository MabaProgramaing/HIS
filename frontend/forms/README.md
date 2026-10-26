# @greenland/forms

A reusable, independently consumable PrimeNG-based field library and (from Phase 2 onward) a
Dynamic Form Framework built on top of it. Deliberately decoupled from `his-shared` -- this is a
standalone product meant to be adopted across future projects, not a HIS-specific component.

Full architecture: [docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md](../../docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md).

## Status

**All 6 phases done.**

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

Phase 5:
- `contracts/draft` -- `DraftIdentity` (scopes a draft to one user + form + mode + record, with an
  optional `instanceKey` for two coexisting Create drafts of the same form), `DraftRecord`
  (`baseVersion` for later conflict detection), `DraftStorage`, `DraftRecoveryPolicy`
  (`'auto' | 'prompt' | 'discard'`), `DraftSyncTransport`.
- `contracts/configuration` extended -- `FormDefinition.version` (schema-compatibility),
  `FieldDefinition.sensitive` (draft persistence exclusion).
- `dynamic-form/drafts/draft-identity` -- `buildDraftId()`.
- `dynamic-form/drafts/local-persistence` -- `createInMemoryDraftStorage()` (the fully-tested
  reference implementation) + `createIndexedDbDraftStorage()` (the real browser adapter, same
  contract -- not unit-tested here, jsdom has no IndexedDB).
- `dynamic-form/drafts/autosave` -- `createAutosaveController()` (debounced, with `flush()` for
  page-unload).
- `dynamic-form/drafts/recovery` -- `recoverDraft()`: a PURE decision (no I/O) --
  `'restored'`/`'needs-confirmation'`/`'discarded'`.
- `dynamic-form/drafts/policies` -- `resolveRecoveryPolicy()` (per-form overrides a global
  default).
- `dynamic-form/drafts/schema-compatibility` -- `isDraftSchemaCompatible()` -- an outdated draft
  is dropped outright, never offered, even under `'auto'`.
- `dynamic-form/drafts/sensitive-field-exclusions` -- `excludeSensitiveFields()`, recursed into
  array rows too.
- `dynamic-form/drafts/retention-and-expiry` -- `isDraftExpired()`/`pruneExpiredDrafts()`.
- `dynamic-form/drafts/conflict-management` -- `hasDraftConflict()` + a deliberately unopinionated
  default resolver (`preferServerOnConflict`, always defers to the server -- never guesses a
  merge).
- `dynamic-form/drafts/server-sync` -- `onConnectivityChange()`/`isOnline()` +
  `createDraftSyncQueue()` (re-queues a failed push instead of dropping it).
- `dynamic-form/drafts/draft-coordinator` -- `createDraftCoordinator()`: ties ALL of the above into
  one per-form orchestrator.
- `FormService.open()`'s new optional `draft` config wires a coordinator into the public API --
  `FormInstanceHandle` gained `draftRecovery`/`draftSaveStatus`/`applyRecoveredDraft`/
  `discardDraft`, inert no-ops (`null`/`'idle'`) when no `draft` config is given.

Phase 5 gate met (verified by test, including through the public `FormService` API): recovery
works after an accidental close/reload -- a draft autosaved by one form instance is restored by a
fresh one with the same identity; sensitive data never reaches persistence; conflicts are
reported, never silently resolved.

Phase 6 (verification/packaging):
- `testing/field-contract-tests` -- a real test (not just a comment) enforcing architecture
  dependency rule #1: nothing under `fields/` imports from `dynamic-form/`, scanned via the
  actual source files on disk.
- `testing/registry-tests` -- registers and renders a brand-new field type defined entirely
  outside this library, with `DynamicFormComponent`'s own source untouched -- the Phase 6 gate,
  "registries can be extended without engine edits." **Found and fixed a real bug in the
  process**: `DynamicFieldHostComponent` used to call `componentRef.setInput('errorMessage', ...)`
  unconditionally on every resolved field -- which THROWS (`NG0303`) for any registered field that
  doesn't declare that input. `errorMessage` is this library's own `field-core` convention
  (`BaseFieldComponent`), not part of `ControlValueAccessor` itself, so a genuinely third-party
  field was never required to have it. Fixed with a cached `reflectComponentType()` check, so a
  field without the convention is now skipped rather than crashing.
- `testing/engine-tests` -- runtime-instance isolation across mode/rules/drafts together (several
  concurrent `FormService.open()` calls never leak state into one another -- architecture §7.8).
- `testing/nested-form-tests` -- a 300-field form builds/updates well under a second (a generous
  guard against an accidental O(n²)/recursive-explosion regression, not a tight perf budget), and
  a 3-level-deep nested array (order → shipments → packages) where reordering the OUTER array
  never disturbs any INNER array's own rows.
- `testing/submission-tests` -- a full, realistic form (a rule-hidden field + a repeatable row
  collection + a real submission) composing every phase's own piece together, not just in
  isolation.

## Field catalog (post-Phase-6, added while converting the first real screens)

Phase 1-6 shipped with only 2 fields (`text`, `autocomplete`) -- enough to prove the engine, not
enough to convert a real page. `multi-select` was added while converting the first real consuming
screen (`/admin/users`'s "create user" form). Before converting more of the system, a system-wide
survey of every form-control shape actually in use (every `his-*` app + `his-shared`'s own
wrappers) was run to build out the rest of the catalog data-driven rather than speculatively:

| Type key | Component | PrimeNG control | Survey prevalence |
|---|---|---|---|
| `text` | `TextFieldComponent` | `pInputText` (text/email/password) | pervasive |
| `select` | `SelectFieldComponent` | `p-select` | 237 usages / 85 files -- the single biggest gap closed |
| `number` | `NumberFieldComponent` | `p-inputnumber` | 150 / 53 -- every numeric field in the system, always this, never a bare `<input type=number>` |
| `textarea` | `TextareaFieldComponent` | `pTextarea` | 74 / 44 |
| `checkbox` | `CheckboxFieldComponent` | `p-checkbox` (binary) | real create/edit-form need smaller than raw count suggests (most `p-checkbox` hits are table inline-edit cells, not form fields) |
| `date` | `DateFieldComponent` | `p-datepicker`, `dataType="string"` | folded into `gl-input`'s date branch, ~35 pages |
| `multi-select` | `MultiSelectFieldComponent` | `p-multiselect` | 65 / 35 |
| `autocomplete` | `AutocompleteFieldComponent` | `p-autocomplete` | n/a (searched, not eager) |

**Deliberately NOT built** (survey-driven, not a guess -- see the fork research this was based on):
- Date **range** (`selectionMode="range"`) -- 1 usage system-wide. A structurally different
  two-value shape; not worth building for one call site.
- Radio buttons -- 1 usage. Rating/colorpicker/slider/inputmask/inputotp/editor/chips/knob/
  treeselect/cascadeselect/selectbutton/listbox -- **zero** usages anywhere in the codebase. Don't
  build a field type speculatively just because PrimeNG offers the control.
- A file/attachment field -- `gl-attachments` is a whole sub-resource panel (host-owned HTTP,
  versioning, a list, 4 outputs), not a single value a `FieldContract` can hold.
- `gl-autocomplete`'s 21 existing call sites are NOT a drop-in swap for `autocomplete-field`:
  `gl-autocomplete`'s control value is the whole selected OBJECT, this library's is the selected
  option's `id` (architecture §7.1, already the more decoupled design) -- migrating those call
  sites is a per-page adaptation, done during each page's own conversion, not a new field type.
- A barcode/RFID scan capability (`glScanInput`) is an input-level behavior to possibly bolt onto
  `text-field` later if a real scanning form shows up, not a field type of its own.

**Real bug found and fixed while wiring the first real screen (`/admin/users`)**:
`isFormSubmittable`'s `form.markAllAsTouched()` on a submit attempt emits neither `valueChanges`
nor `statusChanges` -- only a `TouchedChangeEvent` on Angular's own `control.events`. Without
listening to it, `DynamicFieldHostComponent` never found out a field had been touched, so a field
that was never individually blurred showed NO error on the very first "Create" click against an
empty form. Fixed by also subscribing to `control.events` in `wireControlValueAccessor()`. A
dedicated regression test backs this (`dynamic-field-host.component.spec.ts`).

**A real naming trap, twice now (write it down so a THIRD field doesn't hit it)**: a concrete
field's own template handler must never be named `onChange` -- `BaseFieldComponent` already owns
an instance property of that exact name (the CVA callback `registerOnChange` installs), and a
same-named method on the subclass SILENTLY SHADOWS it. `(onChange)="onChange($event)"` then calls
the CVA callback directly with the raw PrimeNG event object instead of the intended handler --
caught by `multi-select-field`'s own test the first time; every field built since
(`select-field`, `checkbox-field`) uses a distinctly-named handler (`onSelectionChange`,
`onCheckboxChange`, ...) specifically because of this.

**A recurring test gotcha**: several PrimeNG controls (`AutoComplete`, `MultiSelect`, `Select`,
`InputNumber`, `Checkbox`, `DatePicker`) sync an externally-bound `[ngModel]` into their own
internal `modelValue` signal on a MICROTASK, not synchronously within the triggering
`detectChanges()` call. Any test asserting on `<component>().modelValue()` right after a
programmatic `FormControl.setValue()` needs `await fixture.whenStable()` first, or it reads
stale/default data. Caught (again) in `select-field`/`number-field`/`checkbox-field`'s own specs.

## Running unit tests

Run `nx test forms` to execute the unit tests.
