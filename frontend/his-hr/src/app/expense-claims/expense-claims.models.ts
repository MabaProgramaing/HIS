/** `name` must match the GreenLand.Domain.Entities.Hr.ExpenseCategory enum member exactly -- the API returns Category.ToString().
 * `translationKey` maps to `expenseClaims.categories.*` in the i18n catalogs. `label` is a non-localized fallback kept for
 * consumers (e.g. the ESS page) that have not yet been converted to the translate pipe. */
export const EXPENSE_CATEGORIES = [
  { value: 0, name: 'Travel', label: 'Travel', translationKey: 'travel' },
  { value: 1, name: 'Transportation', label: 'Transportation', translationKey: 'transportation' },
  { value: 2, name: 'Accommodation', label: 'Accommodation', translationKey: 'accommodation' },
  { value: 3, name: 'Conference', label: 'Conference', translationKey: 'conference' },
  { value: 4, name: 'Training', label: 'Training', translationKey: 'training' },
  { value: 5, name: 'Medical', label: 'Medical', translationKey: 'medical' },
  { value: 6, name: 'Meals', label: 'Meals', translationKey: 'meals' },
  { value: 7, name: 'Other', label: 'Other', translationKey: 'other' },
] as const;

export const CANCELLABLE_EXPENSE_CLAIM_STATUSES = ['Draft', 'Pending'];

/** `name` must match the GreenLand.Domain.Entities.Hr.ExpenseClaimStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `expenseClaims.statuses.*` in the i18n catalogs. */
export const EXPENSE_CLAIM_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'Pending', translationKey: 'pending' },
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Cancelled', translationKey: 'cancelled' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ExpenseReimbursementStatus enum member exactly -- the API returns
 * ReimbursementStatus.ToString(). `translationKey` maps to `expenseClaims.reimbursementStatuses.*` in the i18n catalogs. */
export const EXPENSE_REIMBURSEMENT_STATUSES = [
  { name: 'NotReimbursed', translationKey: 'notReimbursed' },
  { name: 'Reimbursed', translationKey: 'reimbursed' },
] as const;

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
