export const EXPENSE_CATEGORIES = [
  { value: 0, label: 'Travel' },
  { value: 1, label: 'Transportation' },
  { value: 2, label: 'Accommodation' },
  { value: 3, label: 'Conference' },
  { value: 4, label: 'Training' },
  { value: 5, label: 'Medical' },
  { value: 6, label: 'Meals' },
  { value: 7, label: 'Other' },
] as const;

export const CANCELLABLE_EXPENSE_CLAIM_STATUSES = ['Draft', 'Pending'];

export interface ExpenseClaim {
  id: string;
  employeeId: string;
  employeeName: string;
  claimNumber: string;
  currency: string;
  costCenterId: string | null;
  costCenterName: string | null;
  totalAmount: number;
  status: string;
  currentStage: string | null;
  reimbursementStatus: string;
  reimbursedAt: string | null;
  rejectionReason: string | null;
  cancellationReason: string | null;
  createdAt: string;
}

export interface ExpenseClaimLine {
  id: string;
  expenseClaimId: string;
  category: string;
  amount: number;
  currency: string;
  description: string | null;
}

export interface ExpenseClaimApproval {
  id: string;
  expenseClaimId: string;
  stage: string;
  approverId: string;
  approverName: string;
  decision: string;
  comments: string | null;
  decidedAt: string;
}

export interface CreateExpenseClaimRequest {
  employeeId: string;
  claimNumber: string;
  currency: string;
  costCenterId: string | null;
}

export interface ExpenseClaimLineRequest {
  category: number;
  amount: number;
  currency: string;
  description: string | null;
}
