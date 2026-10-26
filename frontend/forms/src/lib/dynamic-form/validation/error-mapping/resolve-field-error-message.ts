import type { AbstractControl } from '@angular/forms';
import type { FieldDefinition } from '../../../contracts/configuration';

type ErrorMessageFactory = (error: unknown, definition: FieldDefinition) => string;

const BUILT_IN_MESSAGES: Readonly<Record<string, ErrorMessageFactory>> = {
  required: (_error, definition) => `${definition.label ?? definition.key} is required.`,
  email: () => 'Enter a valid email address.',
};

/**
 * Only the FIRST error wins -- showing every simultaneous violation at once is noise, not help.
 * Returns `null` while there's nothing worth showing yet: no error, or the field hasn't been
 * touched/edited (the usual UX convention against flashing "required" before the user does
 * anything). `definition.errorMessages` overrides the built-in text per validator key; an
 * unrecognised key falls back to a generic message rather than a raw key name.
 */
export function resolveFieldErrorMessage(control: AbstractControl, definition: FieldDefinition): string | null {
  if (!control.errors || (!control.touched && !control.dirty)) {
    return null;
  }

  const [key, error] = Object.entries(control.errors)[0];
  const custom = definition.errorMessages?.[key];

  if (custom) {
    return custom;
  }

  const builtIn = BUILT_IN_MESSAGES[key];

  return builtIn ? builtIn(error, definition) : `Invalid value for ${definition.label ?? definition.key}.`;
}
