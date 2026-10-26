import { FormControl, FormGroup, Validators } from '@angular/forms';
import type { FormDefinition } from '../../../contracts/configuration';

/** Builds one `FormControl` per field. Phase 2 scope is flat fields only -- nested groups/arrays are `collections`, Phase 4. */
export function buildFormGroup(definition: FormDefinition, initialValue: Readonly<Record<string, unknown>> = {}): FormGroup {
  const controls: Record<string, FormControl> = {};

  for (const field of definition.fields) {
    const validators = [...(field.required ? [Validators.required] : []), ...(field.validators ?? [])];

    controls[field.key] = new FormControl(initialValue[field.key] ?? null, {
      validators,
      asyncValidators: [...(field.asyncValidators ?? [])],
    });
  }

  return new FormGroup(controls, { validators: [...(definition.groupValidators ?? [])] });
}
