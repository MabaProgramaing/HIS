export interface BalanceSheetLine {
  accountId: string;
  accountCode: string;
  accountName: string;
  balance: number;
}

export interface BalanceSheet {
  fiscalYearId: string;
  fiscalYearName: string;
  fiscalPeriodId: string;
  fiscalPeriodName: string;
  assets: BalanceSheetLine[];
  totalAssets: number;
  liabilities: BalanceSheetLine[];
  totalLiabilities: number;
  equity: BalanceSheetLine[];
  totalEquity: number;
  /** Also expressed in this currency (spec §44 Reporting Currency) when the filtered company has one configured. */
  reportingCurrencyCode: string | null;
  totalAssetsReportingCurrency: number | null;
  totalLiabilitiesReportingCurrency: number | null;
  totalEquityReportingCurrency: number | null;
}
