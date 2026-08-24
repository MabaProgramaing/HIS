/** `name` must match the GreenLand.Domain.Entities.Hr.RequisitionType enum member exactly. */
export const REQUISITION_TYPES = [
  { value: 1, name: 'NewPosition', label: 'New Position' },
  { value: 2, name: 'Replacement', label: 'Replacement' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.RequisitionPriority enum member exactly. */
export const REQUISITION_PRIORITIES = [
  { value: 1, name: 'Low', label: 'Low' },
  { value: 2, name: 'Normal', label: 'Normal' },
  { value: 3, name: 'High', label: 'High' },
  { value: 4, name: 'Urgent', label: 'Urgent' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.RecruitmentChannel enum member exactly. */
export const RECRUITMENT_CHANNELS = [
  { value: 1, name: 'Internal', label: 'Internal' },
  { value: 2, name: 'JobBoard', label: 'Job Board' },
  { value: 3, name: 'Agency', label: 'Agency' },
  { value: 4, name: 'Referral', label: 'Referral' },
  { value: 5, name: 'SocialMedia', label: 'Social Media' },
  { value: 6, name: 'CareerFair', label: 'Career Fair' },
  { value: 7, name: 'Website', label: 'Website' },
  { value: 8, name: 'Other', label: 'Other' },
] as const;

export const REQUISITION_STATUSES = ['Draft', 'PendingApproval', 'Approved', 'Rejected', 'Published', 'OnHold', 'Closed', 'Cancelled'];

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
