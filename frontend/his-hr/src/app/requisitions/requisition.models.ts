/** `name` must match the GreenLand.Domain.Entities.Hr.RequisitionType enum member exactly.
 * `translationKey` maps to `requisitions.types.*` in the i18n catalogs. */
export const REQUISITION_TYPES = [
  { value: 1, name: 'NewPosition', translationKey: 'newPosition' },
  { value: 2, name: 'Replacement', translationKey: 'replacement' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.RequisitionPriority enum member exactly.
 * `translationKey` maps to `requisitions.priorities.*` in the i18n catalogs. */
export const REQUISITION_PRIORITIES = [
  { value: 1, name: 'Low', translationKey: 'low' },
  { value: 2, name: 'Normal', translationKey: 'normal' },
  { value: 3, name: 'High', translationKey: 'high' },
  { value: 4, name: 'Urgent', translationKey: 'urgent' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.RecruitmentChannel enum member exactly.
 * `translationKey` maps to `requisitions.channels.*` in the i18n catalogs. */
export const RECRUITMENT_CHANNELS = [
  { value: 1, name: 'Internal', translationKey: 'internal' },
  { value: 2, name: 'JobBoard', translationKey: 'jobBoard' },
  { value: 3, name: 'Agency', translationKey: 'agency' },
  { value: 4, name: 'Referral', translationKey: 'referral' },
  { value: 5, name: 'SocialMedia', translationKey: 'socialMedia' },
  { value: 6, name: 'CareerFair', translationKey: 'careerFair' },
  { value: 7, name: 'Website', translationKey: 'website' },
  { value: 8, name: 'Other', translationKey: 'other' },
] as const;

export const REQUISITION_STATUSES = ['Draft', 'PendingApproval', 'Approved', 'Rejected', 'Published', 'OnHold', 'Closed', 'Cancelled'];

/** Maps GreenLand.Domain.Entities.Hr.RequisitionStatus enum member names (as returned by the API) to `requisitions.statuses.*` i18n keys. */
export const REQUISITION_STATUS_TRANSLATION_KEYS: Record<string, string> = {
  Draft: 'draft',
  PendingApproval: 'pendingApproval',
  Approved: 'approved',
  Rejected: 'rejected',
  Published: 'published',
  OnHold: 'onHold',
  Closed: 'closed',
  Cancelled: 'cancelled',
};

/** Maps GreenLand.Domain.Entities.Hr.RequisitionApprovalStage enum member names (as returned by the API) to `requisitions.approvalStages.*` i18n keys. */
export const REQUISITION_APPROVAL_STAGE_TRANSLATION_KEYS: Record<string, string> = {
  DepartmentManager: 'departmentManager',
  Hr: 'hr',
  Finance: 'finance',
  Executive: 'executive',
};

/** Maps GreenLand.Domain.Entities.Hr.ApprovalDecision enum member names (as returned by the API) to `requisitions.decisions.*` i18n keys. */
export const APPROVAL_DECISION_TRANSLATION_KEYS: Record<string, string> = {
  Approved: 'approved',
  Rejected: 'rejected',
};

export interface Requisition {
  id: string;
  requisitionNumber: string;
  positionId: string;
  positionCode: string;
  jobId: string;
  jobName: string;
  orgUnitId: string;
  orgUnitName: string;
  requisitionType: string;
  replacementEmployeeId: string | null;
  replacementEmployeeName: string | null;
  vacancyCount: number;
  filledCount: number;
  justification: string;
  budget: number | null;
  expectedSalaryMin: number | null;
  expectedSalaryMax: number | null;
  hiringManagerId: string;
  hiringManagerName: string;
  recruiterId: string | null;
  recruiterName: string | null;
  priority: string;
  requiredHireDate: string | null;
  recruitmentChannel: string;
  status: string;
  currentApprovalStage: string | null;
  publishedAt: string | null;
  closedAt: string | null;
  createdAt: string;
}

export interface RequisitionApproval {
  id: string;
  requisitionId: string;
  stage: string;
  approverId: string;
  approverName: string;
  decision: string;
  comments: string | null;
  decidedAt: string;
}

export interface CreateRequisitionRequest {
  requisitionNumber: string;
  positionId: string;
  requisitionType: number;
  replacementEmployeeId: string | null;
  vacancyCount: number;
  justification: string;
  budget: number | null;
  expectedSalaryMin: number | null;
  expectedSalaryMax: number | null;
  hiringManagerId: string;
  recruiterId: string | null;
  priority: number;
  requiredHireDate: string | null;
  recruitmentChannel: number;
}

export interface UpdateRequisitionRequest {
  id: string;
  requisitionType: number;
  replacementEmployeeId: string | null;
  vacancyCount: number;
  justification: string;
  budget: number | null;
  expectedSalaryMin: number | null;
  expectedSalaryMax: number | null;
  hiringManagerId: string;
  recruiterId: string | null;
  priority: number;
  requiredHireDate: string | null;
  recruitmentChannel: number;
}
