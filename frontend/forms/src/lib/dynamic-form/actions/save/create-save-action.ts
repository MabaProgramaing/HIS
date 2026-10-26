import type { FormAction } from '../../../contracts/action';
import type { SubmissionTransport } from '../../../contracts/submission';
import { submitForm } from '../../submission/submission-coordinator';

/** The standard "Save" action: runs the full submission pipeline. Use `submitForm` directly instead when the caller needs the `SubmissionResult` (success/response/error) -- a dispatched action's return value is a bare `void | Promise<void>`. */
export function createSaveAction<TValue extends Record<string, unknown> = Record<string, unknown>>(
  transport: SubmissionTransport<TValue>,
): FormAction<TValue> {
  return {
    type: 'save',
    execute: async (context) => {
      await submitForm(context.form, context.value, transport);
    },
  };
}
