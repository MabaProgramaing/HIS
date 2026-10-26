import type { FormAction } from '../../../contracts/action';

/** Restores the given value and clears dirty/touched -- the form stays open, ready for another edit. */
export function createResetAction<TValue extends Record<string, unknown> = Record<string, unknown>>(
  value?: Partial<TValue>,
): FormAction<TValue> {
  return {
    type: 'reset',
    execute: (context) => context.reset(value),
  };
}
