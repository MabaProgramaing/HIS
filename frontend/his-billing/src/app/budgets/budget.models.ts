export type BudgetVersionKind = 'Original' | 'Revised' | 'Forecast';

export interface Budget {
  id: string;
  code: string;
  name: string;
  fiscalYearId: string;
  fiscalYearCode: string;
  version: BudgetVersionKind;
  sourceBudgetId: string | null;
  /** Replaced by a revision: history now, no longer changed and no longer counted by Budget Control. */
  isSuperseded: boolean;
  /** Whether Budget Control adds this budget's lines up: not a forecast and not superseded. */
  isControlling: boolean;
}

export interface CreateBudgetRequest {
  code: string;
  name: string;
  fiscalYearId: string;
}

export interface CreateBudgetVersionRequest {
  version: 'Revised' | 'Forecast';
  code: string;
  name: string;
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
