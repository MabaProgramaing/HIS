import { Dispense } from './queue.models';

/**
 * Reverse-as-a-correction rules mirrored from the server (HIS-056), so the button and the dialog do
 * not offer what the server will refuse. The server stays the authority: the window, administration
 * and compounding checks need data the page does not hold and surface as its refusal message.
 */

/** Only a dispense that actually moved stock, and has not already been undone, can be reversed. */
export function isDispenseReversible(dispense: Pick<Dispense, 'status'>): boolean {
  return dispense.status === 'Finalized' || dispense.status === 'PartiallyFinalized';
}

export const REVERSAL_REASON_MAX_LENGTH = 500;

/** A reason is mandatory and bounded; whitespace alone is not a reason. */
export function isReversalReasonValid(reason: string | null | undefined): boolean {
  const trimmed = (reason ?? '').trim();
  return trimmed.length > 0 && trimmed.length <= REVERSAL_REASON_MAX_LENGTH;
}
