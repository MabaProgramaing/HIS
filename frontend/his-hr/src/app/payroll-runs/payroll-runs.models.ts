/** `value` must match GreenLand.Domain.Entities.Hr.PayrollRunType. */
export const PAYROLL_RUN_TYPES = [
  { value: 1, label: 'Regular' },
  { value: 2, label: 'Off-Cycle' },
  { value: 3, label: 'Retroactive' },
  { value: 4, label: 'Back Pay' },
  { value: 5, label: 'Salary Adjustment' },
  { value: 6, label: 'Bonus Run' },
  { value: 7, label: 'Final Settlement' },
] as const;

export const CANCELLABLE_PAYROLL_RUN_STATUSES = [
  'Draft',
  'DataCollection',
  'Calculated',
  'Validated',
  'ExceptionReview',
  'PendingApproval',
];

export interface PayrollRun {
  id: string;
  payrollRunNumber: string;
  facilityId: string | null;
  facilityName: string | null;
  runType: string;
  payPeriodStart: string;
  payPeriodEnd: string;
  status: string;
  currentApprovalStage: string | null;
  hasExceptions: boolean;
  exceptionSummary: string | null;
  adjustsPayrollRunId: string | null;
  reversalOfPayrollRunId: string | null;
  rejectionReason: string | null;
  cancellationReason: string | null;
  reversalReason: string | null;
  finalizedAt: string | null;
  lockedAt: string | null;
  createdAt: string;
}

export interface PayrollRunApproval {
  id: string;
  payrollRunId: string;
  stage: string;
  approverId: string;
  approverName: string;
  decision: string;
  comments: string | null;
  decidedAt: string;
}

export interface CreatePayrollRunRequest {
  payrollRunNumber: string;
  facilityId: string | null;
  runType: number;
  payPeriodStart: string;
  payPeriodEnd: string;
  adjustsPayrollRunId: string | null;
}
