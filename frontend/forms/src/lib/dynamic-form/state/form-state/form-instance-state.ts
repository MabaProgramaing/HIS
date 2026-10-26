import { type Signal, signal } from '@angular/core';
import type { FormGroup } from '@angular/forms';

export interface FormInstanceState {
  readonly valid: Signal<boolean>;
  readonly dirty: Signal<boolean>;
  dispose(): void;
}

/**
 * Mirrors a `FormGroup`'s validity/dirtiness onto plain signals a `FormInstanceHandle` exposes --
 * kept separate from `FormService` so the state-tracking itself is independently testable
 * (architecture: `state` owns "mutable per-instance runtime state", not the public-api surface).
 */
export function trackFormInstanceState(form: FormGroup): FormInstanceState {
  const valid = signal(form.valid);
  const dirty = signal(form.dirty);

  const statusSub = form.statusChanges.subscribe(() => valid.set(form.valid));
  const valueSub = form.valueChanges.subscribe(() => dirty.set(form.dirty));

  return {
    valid: valid.asReadonly(),
    dirty: dirty.asReadonly(),
    dispose: () => {
      statusSub.unsubscribe();
      valueSub.unsubscribe();
    },
  };
}
