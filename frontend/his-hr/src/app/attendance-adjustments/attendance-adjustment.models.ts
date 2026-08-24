/** `value` must match GreenLand.Domain.Entities.Hr.AttendanceAdjustmentType. */
export const ADJUSTMENT_TYPES = [
  { value: 1, label: 'Missing Punch Correction' },
  { value: 2, label: 'Time Correction' },
  { value: 3, label: 'Manual Addition' },
] as const;

export const ADJUSTMENT_STATUSES = ['Pending', 'Applied', 'Rejected'];

export interface AttendanceAdjustmentRequest {
  id: string;
  employeeId: string;
  employeeName: string;
  attendanceDate: string;
  adjustmentType: string;
  requestedCheckInAt: string | null;
  requestedCheckOutAt: string | null;
  reason: string;
  status: string;
  currentStage: string | null;
  createdAt: string;
}

export interface AttendanceAdjustmentApproval {
  id: string;
  attendanceAdjustmentRequestId: string;
  stage: string;
  approverId: string;
  approverName: string;
  decision: string;
  comments: string | null;
  decidedAt: string;
}
