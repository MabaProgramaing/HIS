import type { FormArray } from '@angular/forms';
import type { ArrayFieldState } from './array-field-state';

/**
 * `buildFormGroup` returns a plain `FormGroup` (unchanged signature, so every Phase 1-3 caller
 * keeps working as-is) -- a field's `ArrayFieldState` (for add/remove/move actions) is looked up
 * here instead, keyed by the `FormArray` CONTROL INSTANCE itself. A `WeakMap` so this never
 * outlives (or leaks) the control it describes.
 */
const registry = new WeakMap<FormArray, ArrayFieldState>();

export function registerArrayFieldState(formArray: FormArray, state: ArrayFieldState): void {
  registry.set(formArray, state);
}

/** `form.get(key)` for an array field, then this -- `undefined` if that control isn't a registered array field. */
export function getArrayFieldState(formArray: FormArray): ArrayFieldState | undefined {
  return registry.get(formArray);
}
