/** `value` must match GreenLand.Domain.Entities.Hr.ShiftSwapType. */
export const SHIFT_SWAP_TYPES = [
  { value: 1, label: 'Swap' },
  { value: 2, label: 'Offer' },
  { value: 3, label: 'Pickup' },
] as const;

export interface ShiftSwapRequest {
  id: string;
  type: string;
  requesterEmployeeId: string;
  requesterEmployeeName: string;
  requesterEntryId: string;
  requesterEntryDate: string;
  requesterShiftName: string;
  targetEmployeeId: string;
  targetEmployeeName: string;
  targetEntryId: string | null;
  targetEntryDate: string | null;
  targetShiftName: string | null;
  reason: string | null;
  status: string;
  decidedByEmployeeId: string | null;
  decidedByEmployeeName: string | null;
  decisionComments: string | null;
  decidedAt: string | null;
  createdAt: string;
}
