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
