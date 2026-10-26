# @greenland/forms

A reusable, independently consumable PrimeNG-based field library and (from Phase 2 onward) a
Dynamic Form Framework built on top of it. Deliberately decoupled from `his-shared` -- this is a
standalone product meant to be adopted across future projects, not a HIS-specific component.

Full architecture: [docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md](../../docs/frontend/his-shared/2026-10-26-primeng-dynamic-form-architecture.md).

## Status

**Phase 1 -- Contracts and standalone field foundations: in progress.**

Done:
- `contracts/field` -- `FieldContract<TValue>`, `AsyncFieldContract<TValue>`.
- `contracts/value` -- `ValueAdapterContract`.
- `contracts/data-source` -- `FieldOptionSource`, `FieldOption` (the Phase 1 minimal shape; the
  richer paginated/lazy-loading/cancellable version lives under `dynamic-form/data-sources` once
  the engine exists, Phase 3).
- `fields/field-core` -- `BaseFieldComponent` (shared CVA + `label`/`required`/`errorMessage`
  inputs every field inherits), `FieldShellComponent` (shared label/control-slot/error layout),
  `FieldErrorComponent`, plus the small `field-state`/`accessibility` helpers both use.
- `fields/text-field` -- the canonical primitive field (no data source, no value adapter).
- `fields/autocomplete-field` -- the canonical async field: distinguishes control value (a
  selected option's `id`), display value (its `label`), and submission value (the same `id`),
  resolves a programmatically-set id back to its label via the injected `FieldOptionSource`, and
  never commits free-typed text as a value (structured-data policy).

Not yet built (later phases, see the architecture doc's own ordering, section 10): the engine,
registries, presentations (Dialog/Drawer/Page/Inline), rules, full validation, richer data-sources,
nested collections/submission, and the draft subsystem.

## Running unit tests

Run `nx test forms` to execute the unit tests.
