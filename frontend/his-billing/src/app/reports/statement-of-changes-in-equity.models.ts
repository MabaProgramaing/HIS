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
  /** Also expressed in this currency (spec §44 Reporting Currency) when the filtered company has one configured. */
  reportingCurrencyCode: string | null;
  totalEndingEquityReportingCurrency: number | null;
  impliedEndingEquityIfClosedReportingCurrency: number | null;
}
