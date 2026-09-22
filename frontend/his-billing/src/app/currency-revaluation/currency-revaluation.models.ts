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
  accountId: string;
  currencyCode: string;
  fiscalPeriodId: string;
  periodEndDate: string;
  gainAccountId: string;
  lossAccountId: string;
}
