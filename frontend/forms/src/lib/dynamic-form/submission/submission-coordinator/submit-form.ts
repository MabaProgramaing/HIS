import type { FormGroup } from '@angular/forms';
import type { Observable } from 'rxjs';
import { firstValueFrom, isObservable } from 'rxjs';
import type { SubmissionResult, SubmissionTransport } from '../../../contracts/submission';
import { finalizeSubmission } from '../post-submit-finalization';
import { isFormSubmittable } from '../pre-submit-validation';

async function toPromise<T>(value: Observable<T> | Promise<T>): Promise<T> {
  return isObservable(value) ? firstValueFrom(value) : value;
}

/**
 * The coordinated pipeline (architecture §7.6): validate -> build the payload (the caller's
 * `buildPayload`, typically `handle.value()` so it already went through the active-field-policy
 * exclusion of hidden fields) -> transmit -> finalize only on CONFIRMED success. A failed or
 * unconfirmed submission -- invalid form, or the transport rejecting -- returns `success: false`
 * and touches NOTHING else: the form's values/dirty state are exactly as the user left them,
 * ready to fix and retry (architecture §7.6: "failed or unconfirmed submission preserves drafts").
 */
export async function submitForm<TValue extends Record<string, unknown>, TResponse = unknown>(
  form: FormGroup,
  buildPayload: () => TValue,
  transport: SubmissionTransport<TValue, TResponse>,
): Promise<SubmissionResult<TResponse>> {
  if (!isFormSubmittable(form)) {
    return { success: false, error: 'validation' };
  }

  try {
    const response = await toPromise(transport.submit(buildPayload()));
    finalizeSubmission(form);
    return { success: true, response };
  } catch (error) {
    return { success: false, error };
  }
}
