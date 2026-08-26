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
}
