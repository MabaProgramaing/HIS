import type { FormGroup } from '@angular/forms';

/**
 * Marks every control touched (so error text actually shows, matching `resolveFieldErrorMessage`'s
 * own touched/dirty gate) and reports whether the form is valid. Deliberately separate from the
 * coordinator so "did we even try to submit an invalid form" is independently testable.
 */
export function isFormSubmittable(form: FormGroup): boolean {
  form.markAllAsTouched();
  return form.valid;
}
