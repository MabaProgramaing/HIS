/** `name` must match the GreenLand.Domain.Entities.Hr.ShiftSwapType enum member exactly -- the API returns Type.ToString().
 * `translationKey` maps to `shiftMarketplace.types.*` in the i18n catalogs. */
export const SHIFT_SWAP_TYPES = [
  { value: 1, name: 'Swap', translationKey: 'swap' },
  { value: 2, name: 'Offer', translationKey: 'offer' },
  { value: 3, name: 'Pickup', translationKey: 'pickup' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ShiftSwapStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `shiftMarketplace.statuses.*` in the i18n catalogs. */
export const SHIFT_SWAP_STATUSES = [
  { name: 'Pending', translationKey: 'pending' },
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Cancelled', translationKey: 'cancelled' },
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
