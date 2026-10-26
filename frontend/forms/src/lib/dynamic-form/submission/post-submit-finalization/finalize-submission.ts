import type { FormGroup } from '@angular/forms';

/** Marks the form pristine again after a CONFIRMED successful submission -- never call this on failure (architecture §7.6: "failed or unconfirmed submission preserves drafts"/form state). */
export function finalizeSubmission(form: FormGroup): void {
  form.markAsPristine();
}
