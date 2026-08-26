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
}
