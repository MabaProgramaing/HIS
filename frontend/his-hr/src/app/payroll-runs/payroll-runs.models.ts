/** `name` must match the GreenLand.Domain.Entities.Hr.PayrollRunType enum member exactly -- the API returns RunType.ToString().
 * `translationKey` maps to `payrollRuns.types.*` in the i18n catalogs. */
export const PAYROLL_RUN_TYPES = [
  { value: 1, name: 'Regular', translationKey: 'regular' },
  { value: 2, name: 'OffCycle', translationKey: 'offCycle' },
  { value: 3, name: 'Retroactive', translationKey: 'retroactive' },
  { value: 4, name: 'BackPay', translationKey: 'backPay' },
  { value: 5, name: 'SalaryAdjustment', translationKey: 'salaryAdjustment' },
  { value: 6, name: 'BonusRun', translationKey: 'bonusRun' },
  { value: 7, name: 'FinalSettlement', translationKey: 'finalSettlement' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PayrollRunStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `payrollRuns.statuses.*` in the i18n catalogs. */
export const PAYROLL_RUN_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'DataCollection', translationKey: 'dataCollection' },
  { name: 'Calculated', translationKey: 'calculated' },
  { name: 'Validated', translationKey: 'validated' },
  { name: 'ExceptionReview', translationKey: 'exceptionReview' },
  { name: 'PendingApproval', translationKey: 'pendingApproval' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Finalized', translationKey: 'finalized' },
  { name: 'Locked', translationKey: 'locked' },
  { name: 'BankPaymentGenerated', translationKey: 'bankPaymentGenerated' },
  { name: 'Posted', translationKey: 'posted' },
  { name: 'Cancelled', translationKey: 'cancelled' },
  { name: 'Reversed', translationKey: 'reversed' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PayrollApprovalStage enum member exactly -- the API returns Stage.ToString().
 * `translationKey` maps to `payrollRuns.stages.*` in the i18n catalogs. */
export const PAYROLL_APPROVAL_STAGES = [
  { name: 'HrApproval', translationKey: 'hrApproval' },
  { name: 'FinanceApproval', translationKey: 'financeApproval' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ApprovalDecision enum member exactly -- the API returns Decision.ToString().
 * `translationKey` maps to `payrollRuns.decisions.*` in the i18n catalogs. */
export const PAYROLL_APPROVAL_DECISIONS = [
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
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
