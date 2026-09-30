export interface TaxCode {
  id: string;
  code: string;
  name: string;
  rate: number;
  effectiveFrom: string;
  effectiveTo: string | null;
  isActive: boolean;
}

export interface CreateTaxCodeRequest {
  code: string;
  name: string;
  rate: number;
  effectiveFrom: string;
  effectiveTo: string | null;
}

export type TaxDirection = 'Output' | 'Input';

export interface TaxTransaction {
  id: string;
  taxCodeId: string;
  taxCodeCode: string;
  direction: TaxDirection;
  transactionDate: string;
  taxableAmount: number;
  rateApplied: number;
  taxAmount: number;
  fiscalPeriodId: string;
  journalEntryId: string;
  description: string | null;
  /** A credit/debit note or return taking tax back; its amounts are negative. */
  isReversal: boolean;
  sourceLineNumber: number | null;
}

export interface RecordTaxTransactionRequest {
  taxCodeId: string;
  direction: TaxDirection;
  transactionDate: string;
  taxableAmount: number;
  fiscalPeriodId: string;
  taxAccountId: string;
  offsetAccountId: string;
  description: string | null;
}

export interface TaxSummary {
  totalOutputTax: number;
  totalInputTax: number;
  netTaxPayable: number;
  totalOutputTaxable: number;
  totalInputTaxable: number;
  zeroRatedOutputTaxable: number;
  zeroRatedInputTaxable: number;
}

export interface TaxGroupMember {
  id: string;
  taxCodeId: string;
  taxCodeCode: string;
  taxCodeRate: number;
  sortOrder: number;
  isCompound: boolean;
}

export interface TaxGroup {
  id: string;
  code: string;
  name: string;
  isActive: boolean;
  members: TaxGroupMember[];
}

export interface CreateTaxGroupRequest {
  code: string;
  name: string;
}

export interface AddTaxGroupMemberRequest {
  taxCodeId: string;
  isCompound: boolean;
}
