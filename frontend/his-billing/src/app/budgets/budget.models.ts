export interface Budget {
  id: string;
  code: string;
  name: string;
  fiscalYearId: string;
  fiscalYearCode: string;
  version: string;
}

export interface CreateBudgetRequest {
  code: string;
  name: string;
  fiscalYearId: string;
}

export interface BudgetLine {
  id: string;
  budgetId: string;
  accountId: string;
  accountCode: string;
  costCenterId: string | null;
  costCenterCode: string | null;
  fiscalPeriodId: string;
  fiscalPeriodName: string;
  budgetedAmount: number;
}

export interface AddBudgetLineRequest {
  accountId: string;
  costCenterId: string | null;
  fiscalPeriodId: string;
  budgetedAmount: number;
}

export interface BudgetVsActualLine {
  accountId: string;
  accountCode: string;
  accountName: string;
  costCenterId: string | null;
  costCenterCode: string | null;
  budgetedAmount: number;
  actualAmount: number;
  varianceAmount: number;
  variancePercentage: number | null;
}
