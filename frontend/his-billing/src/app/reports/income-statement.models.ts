export interface IncomeStatementLine {
  accountId: string;
  accountCode: string;
  accountName: string;
  amount: number;
}

export interface IncomeStatement {
  fiscalYearId: string;
  fiscalYearName: string;
  fiscalPeriodId: string;
  fiscalPeriodName: string;
  revenue: IncomeStatementLine[];
  totalRevenue: number;
  expenses: IncomeStatementLine[];
  totalExpenses: number;
  /** Null when the viewer is not granted View Net Profit (spec §61). */
  netIncome: number | null;
  /** Also expressed in this currency (spec §44 Reporting Currency) when the filtered company has one configured. */
  reportingCurrencyCode: string | null;
  totalRevenueReportingCurrency: number | null;
  totalExpensesReportingCurrency: number | null;
  netIncomeReportingCurrency: number | null;
}
