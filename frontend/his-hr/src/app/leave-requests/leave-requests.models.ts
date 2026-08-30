/** `name` must match the GreenLand.Domain.Entities.Hr.LeaveRequestStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `leaveRequests.statuses.*` in the i18n catalogs. */
export const LEAVE_REQUEST_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'Pending', translationKey: 'pending' },
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Cancelled', translationKey: 'cancelled' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.LeaveRequestApprovalStage enum member exactly -- the API returns
 * CurrentStage?.ToString() / Stage.ToString(). `translationKey` maps to `leaveRequests.stages.*` in the i18n catalogs. */
export const LEAVE_REQUEST_STAGES = [
  { name: 'ManagerReview', translationKey: 'managerReview' },
  { name: 'HrReview', translationKey: 'hrReview' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ApprovalDecision enum member exactly -- the API returns Decision.ToString().
 * `translationKey` maps to `leaveRequests.decisions.*` in the i18n catalogs. */
export const LEAVE_REQUEST_DECISIONS = [
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
] as const;

export interface LeaveRequest {
  id: string;
  employeeId: string;
  employeeName: string;
  leaveTypeId: string;
  leaveTypeName: string;
  startDate: string;
  endDate: string;
  totalDays: number;
  isHalfDay: boolean;
  reason: string | null;
  attachmentDocumentId: string | null;
  status: string;
  currentStage: string | null;
  rejectionReason: string | null;
  cancelledAt: string | null;
  cancelledReason: string | null;
  createdAt: string;
  isRoutedThroughWorkflowPlatform: boolean;
}

export interface LeaveRequestApproval {
  id: string;
  leaveRequestId: string;
  stage: string;
  approverId: string;
  approverName: string;
  decision: string;
  comments: string | null;
  decidedAt: string;
}

export interface CreateLeaveRequestRequest {
  employeeId: string;
  leaveTypeId: string;
  startDate: string;
  endDate: string;
  isHalfDay: boolean;
  reason: string | null;
  attachmentDocumentId: string | null;
}
