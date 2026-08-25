export const COMPENSATION_CHANGE_TYPES = [
  { value: 0, label: 'Merit' },
  { value: 1, label: 'Promotion' },
  { value: 2, label: 'Market Adjustment' },
  { value: 3, label: 'Cost of Living Adjustment' },
  { value: 4, label: 'Retention' },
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
