export type AccrualType = 'ExpenseAccrual' | 'RevenueAccrual';
export type AccrualStatus = 'Posted' | 'Reversed';

export interface Accrual {
  id: string;
  number: string;
  type: AccrualType;
  accrualAccountId: string;
  accrualAccountCode: string;
  accrualAccountName: string;
  recognitionAccountId: string;
  recognitionAccountCode: string;
  recognitionAccountName: string;
  amount: number;
  entryDate: string;
  description: string | null;
  status: AccrualStatus;
  journalEntryId: string;
  reversalJournalEntryId: string | null;
  /** The group company it belongs to; null in a single-company setup. */
  companyId: string | null;
}

export interface CreateAccrualRequest {
  type: AccrualType;
  accrualAccountId: string;
  recognitionAccountId: string;
  amount: number;
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
  /** The group company it belongs to; null in a single-company setup. */
  companyId: string | null;
}

export interface ReverseAccrualRequest {
  fiscalPeriodId: string;
  entryDate: string;
  description: string | null;
}

export const ACCRUAL_TYPES: AccrualType[] = ['ExpenseAccrual', 'RevenueAccrual'];
