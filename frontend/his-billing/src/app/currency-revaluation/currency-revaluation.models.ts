export interface CurrencyRevaluation {
  id: string;
  accountId: string;
  accountCode: string;
  accountName: string;
  currencyCode: string;
  periodEndDate: string;
  foreignBalance: number;
  rateUsed: number;
  adjustmentAmount: number;
  journalEntryId: string;
}

export interface RunCurrencyRevaluationRequest {
  /** Revalue only this company's exposure on the account, booked to it; null for the account as a whole. */
  companyId?: string | null;
  accountId: string;
  currencyCode: string;
  fiscalPeriodId: string;
  periodEndDate: string;
  gainAccountId: string;
  lossAccountId: string;
}
