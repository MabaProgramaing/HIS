export type PeriodClosingTaskType =
  | 'BankReconciliation'
  | 'ArReview'
  | 'ApReview'
  | 'InventoryValuation'
  | 'InventoryReconciliation'
  | 'Depreciation'
  | 'Accruals'
  | 'Prepayments'
  | 'FxRevaluation'
  | 'TaxReview'
  | 'TrialBalanceReview'
  | 'PeriodClose';

export interface PeriodClosingChecklistItem {
  id: string;
  taskType: PeriodClosingTaskType;
  sortOrder: number;
  isCompleted: boolean;
  completedAt: string | null;
  completedBy: string | null;
  notes: string | null;
}

export interface PeriodClosingChecklist {
  id: string;
  fiscalPeriodId: string;
  isFullyComplete: boolean;
  items: PeriodClosingChecklistItem[];
}

export interface TaskInfo {
  label: string;
  routerLink: string | null;
}

export const TASK_INFO: Record<PeriodClosingTaskType, TaskInfo> = {
  BankReconciliation: { label: 'Bank Reconciliation', routerLink: '/bank-reconciliations' },
  ArReview: { label: 'AR Review', routerLink: '/ar-aging' },
  ApReview: { label: 'AP Review', routerLink: '/ap-aging' },
  InventoryValuation: { label: 'Inventory Valuation', routerLink: null },
  InventoryReconciliation: { label: 'Inventory Reconciliation', routerLink: null },
  Depreciation: { label: 'Depreciation', routerLink: '/fixed-assets' },
  Accruals: { label: 'Accruals', routerLink: '/accruals' },
  Prepayments: { label: 'Prepayments', routerLink: '/prepaid-schedules' },
  FxRevaluation: { label: 'FX Revaluation', routerLink: '/currency-revaluation' },
  TaxReview: { label: 'Tax Review', routerLink: '/tax' },
  TrialBalanceReview: { label: 'Trial Balance Review', routerLink: '/trial-balance' },
  PeriodClose: { label: 'Period Close', routerLink: '/fiscal-years' },
};
