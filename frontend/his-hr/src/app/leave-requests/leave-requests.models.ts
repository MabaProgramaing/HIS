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
