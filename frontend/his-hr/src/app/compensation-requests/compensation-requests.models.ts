/** `name` must match the GreenLand.Domain.Entities.Hr.CompensationChangeType enum member exactly -- the API returns ChangeType.ToString().
 * `translationKey` maps to `compensationRequests.changeTypes.*` in the i18n catalogs. */
export const COMPENSATION_CHANGE_TYPES = [
  { value: 0, name: 'Merit', translationKey: 'merit' },
  { value: 1, name: 'Promotion', translationKey: 'promotion' },
  { value: 2, name: 'MarketAdjustment', translationKey: 'marketAdjustment' },
  { value: 3, name: 'CostOfLivingAdjustment', translationKey: 'costOfLivingAdjustment' },
  { value: 4, name: 'Retention', translationKey: 'retention' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CompensationRequestStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `compensationRequests.statuses.*` in the i18n catalogs. */
export const COMPENSATION_REQUEST_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'Pending', translationKey: 'pending' },
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Cancelled', translationKey: 'cancelled' },
  { name: 'ReturnedForModification', translationKey: 'returnedForModification' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ApprovalDecision enum member exactly -- the API returns Decision.ToString().
 * `translationKey` maps to `compensationRequests.decisions.*` in the i18n catalogs. */
export const COMPENSATION_APPROVAL_DECISIONS = [
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
] as const;

export const CANCELLABLE_COMPENSATION_REQUEST_STATUSES = ['Draft', 'Pending'];

export interface CompensationChangeRequest {
  id: string;
  employeeId: string;
  employeeName: string;
  changeType: string;
  currentSalary: number;
  proposedSalary: number;
  effectiveDate: string;
  justification: string | null;
  performanceScore: number | null;
  departmentBudgetAmount: number | null;
  status: string;
  currentStage: string | null;
  rejectionReason: string | null;
  cancelledReason: string | null;
  resultingContractId: string | null;
  createdAt: string;
}

export interface CompensationChangeRequestApproval {
  id: string;
  compensationChangeRequestId: string;
  stage: string;
  approverId: string;
  approverName: string;
  decision: string;
  comments: string | null;
  decidedAt: string;
}

export interface CreateCompensationChangeRequestRequest {
  employeeId: string;
  changeType: number;
  proposedSalary: number;
  effectiveDate: string;
  justification: string | null;
  performanceScore: number | null;
  departmentBudgetAmount: number | null;
}
