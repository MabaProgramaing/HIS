import type { FormGroup } from '@angular/forms';

/**
 * The ingredients a `FormAction` gets to act on -- deliberately NOT a `FormInstanceHandle`
 * (`public-api` depends on `dynamic-form`, never the reverse, so this layer can't reference it).
 */
export interface FormActionContext<TValue extends Record<string, unknown> = Record<string, unknown>> {
  readonly form: FormGroup;
  value(): TValue;
  reset(value?: Partial<TValue>): void;
}

/** A named, dispatchable command (Save/Cancel/Reset/a custom one) -- definition and dispatch are separate from execution (architecture §7.6). */
export interface FormAction<TValue extends Record<string, unknown> = Record<string, unknown>> {
  readonly type: string;
  execute(context: FormActionContext<TValue>): void | Promise<void>;
}
