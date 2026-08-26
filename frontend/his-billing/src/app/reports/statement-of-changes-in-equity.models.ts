export interface EquityAccountChange {
  accountId: string;
  accountCode: string;
  accountName: string;
  beginningBalance: number;
  periodActivity: number;
  endingBalance: number;
}

export interface StatementOfChangesInEquity {
  fiscalYearId: string;
  fiscalYearName: string;
  fiscalPeriodId: string;
  fiscalPeriodName: string;
  equityAccounts: EquityAccountChange[];
  totalBeginningEquity: number;
  totalPeriodActivity: number;
  totalEndingEquity: number;
  netIncomeForPeriod: number;
  impliedEndingEquityIfClosed: number;
}
