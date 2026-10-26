import type { Signal } from '@angular/core';
import type { FormGroup } from '@angular/forms';
import type { FormMode } from '../../contracts/state';

/**
 * The control surface `FormService.open()` hands back. Each open form has its own isolated
 * identity, control tree and state (architecture §7.8) -- nothing here is shared mutable module
 * state. Rendering is the caller's job: bind `form` to a `<pf-dynamic-form>`.
 */
export interface FormInstanceHandle<TValue extends Record<string, unknown> = Record<string, unknown>> {
  readonly id: string;
  readonly form: FormGroup;
  readonly mode: Signal<FormMode>;
  readonly valid: Signal<boolean>;
  readonly dirty: Signal<boolean>;
  setMode(mode: FormMode): void;
  value(): TValue;
  reset(value?: Partial<TValue>): void;
  /** Releases this instance's subscriptions. Phase 5 (drafts) decides what else "close" preserves. */
  close(): void;
}
