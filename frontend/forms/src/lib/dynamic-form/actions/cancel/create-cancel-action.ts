import type { FormAction } from '../../../contracts/action';

/**
 * Discards the current edit session, restoring `originalValue` (typically what the form opened
 * with). Mechanically the same as `createResetAction` right now (no draft subsystem yet to
 * discard FROM -- that's Phase 5), but deliberately its OWN action type: a host distinguishes
 * "Cancel" (leaving the form) from "Reset" (starting over while staying) -- e.g. to show a
 * confirmation prompt for one but not the other -- without this module knowing or caring which.
 */
export function createCancelAction<TValue extends Record<string, unknown> = Record<string, unknown>>(
  originalValue?: Partial<TValue>,
): FormAction<TValue> {
  return {
    type: 'cancel',
    execute: (context) => context.reset(originalValue),
  };
}
