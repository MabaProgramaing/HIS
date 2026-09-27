export interface CashFlowLine {
  accountId: string;
  accountCode: string;
  accountName: string;
  amount: number;
}

export interface CashFlowStatement {
  fiscalYearId: string;
  fiscalYearName: string;
  fiscalPeriodId: string;
  fiscalPeriodName: string;
  operatingActivities: CashFlowLine[];
  netOperatingCashFlow: number;
  investingActivities: CashFlowLine[];
  netInvestingCashFlow: number;
  financingActivities: CashFlowLine[];
  netFinancingCashFlow: number;
  uncategorizedActivities: CashFlowLine[];
  netUncategorizedCashFlow: number;
  netChangeInCash: number;
  beginningCash: number;
  endingCash: number;
  /** Also expressed in this currency (spec §44 Reporting Currency) when the filtered company has one configured. */
  reportingCurrencyCode: string | null;
  netChangeInCashReportingCurrency: number | null;
  beginningCashReportingCurrency: number | null;
  endingCashReportingCurrency: number | null;
}
