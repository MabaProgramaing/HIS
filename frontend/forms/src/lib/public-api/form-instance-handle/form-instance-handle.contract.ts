import type { Signal } from '@angular/core';
import type { FormGroup } from '@angular/forms';
import type { DraftRecoveryOutcome, DraftSaveStatus } from '../../dynamic-form/drafts';
import type { FormMode } from '../../contracts/state';

/**
 * The control surface `FormService.open()` hands back. Each open form has its own isolated
 * identity, control tree and state (architecture §7.8) -- nothing here is shared mutable module
 * state. Rendering is the caller's job: bind `form` to a `<pf-dynamic-form>`.
 *
 * The draft-related members are always present but are harmless no-ops/static values
 * (`draftRecovery` stays `null`, `draftSaveStatus` stays `'idle'`) when `FormService.open()`
 * wasn't given a `draft` config -- callers never need to branch on whether drafts are in use.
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
  /** Releases this instance's subscriptions. Close is NOT discard -- a draft, if any, survives a close (architecture §7.7). */
  close(): void;

  readonly draftRecovery: Signal<DraftRecoveryOutcome | null>;
  readonly draftSaveStatus: Signal<DraftSaveStatus>;
  /** Applies a `'needs-confirmation'` draft the host decided to accept. */
  applyRecoveredDraft(): void;
  /** Explicit discard, or the host's own cleanup after a confirmed successful submission (architecture §7.7: both are valid deletion triggers). */
  discardDraft(): void;
}
