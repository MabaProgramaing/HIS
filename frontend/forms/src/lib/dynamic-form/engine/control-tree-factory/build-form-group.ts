import type { AbstractControl } from '@angular/forms';
import { FormControl, FormGroup, Validators } from '@angular/forms';
import { isArrayFieldDefinition } from '../../../contracts/collection';
import type { FormDefinition } from '../../../contracts/configuration';
import { createArrayFieldState, registerArrayFieldState } from '../../collections/form-array';

/**
 * Builds one control per field: a plain `FormControl` for a leaf field, or a real `FormArray`
 * (via `createArrayFieldState`) for an `ArrayFieldDefinition` -- look up that field's
 * `ArrayFieldState` (for add/remove/move) with `getArrayFieldState(form.get(key) as FormArray)`.
 * Passes itself as the row-group factory, so a row can itself contain another array field
 * (nested collections) without `collections/form-array` ever importing this module back.
 */
export function buildFormGroup(definition: FormDefinition, initialValue: Readonly<Record<string, unknown>> = {}): FormGroup {
  const controls: Record<string, AbstractControl> = {};

  for (const field of definition.fields) {
    if (isArrayFieldDefinition(field)) {
      const initialItems = (initialValue[field.key] as Readonly<Record<string, unknown>>[] | undefined) ?? [];
      const state = createArrayFieldState(field, initialItems, buildFormGroup);

      registerArrayFieldState(state.formArray, state);
      controls[field.key] = state.formArray;
      continue;
    }

    const validators = [...(field.required ? [Validators.required] : []), ...(field.validators ?? [])];

    controls[field.key] = new FormControl(initialValue[field.key] ?? null, {
      validators,
      asyncValidators: [...(field.asyncValidators ?? [])],
    });
  }

  return new FormGroup(controls, { validators: [...(definition.groupValidators ?? [])] });
}
