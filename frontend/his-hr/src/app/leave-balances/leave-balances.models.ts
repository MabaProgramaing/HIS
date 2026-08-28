/** `name` must match the GreenLand.Domain.Entities.Hr.LeaveLedgerEntryType enum member exactly -- the API returns EntryType.ToString().
 * `translationKey` maps to `leaveBalances.ledger.entryTypes.*` in the i18n catalogs. */
export const LEAVE_LEDGER_ENTRY_TYPES = [
  { name: 'OpeningBalance', translationKey: 'openingBalance' },
  { name: 'Accrual', translationKey: 'accrual' },
  { name: 'Consumption', translationKey: 'consumption' },
  { name: 'Reservation', translationKey: 'reservation' },
  { name: 'ReservationRelease', translationKey: 'reservationRelease' },
  { name: 'Adjustment', translationKey: 'adjustment' },
  { name: 'Expiry', translationKey: 'expiry' },
  { name: 'Encashment', translationKey: 'encashment' },
  { name: 'CarryForward', translationKey: 'carryForward' },
] as const;

export interface LeaveBalance {
  id: string;
  employeeId: string;
  employeeName: string;
  leaveTypeId: string;
  leaveTypeName: string;
  policyYear: number;
  openingBalance: number;
  accruedToDate: number;
  adjustedToDate: number;
  reservedToDate: number;
  consumedToDate: number;
  expiredToDate: number;
  encashedToDate: number;
  remainingBalance: number;
}

export interface LeaveLedgerEntry {
  id: string;
  employeeId: string;
  leaveTypeId: string;
  policyYear: number;
  entryType: string;
  amount: number;
  effectiveDate: string;
  referenceType: string | null;
  referenceId: string | null;
  notes: string | null;
  createdAt: string;
}
