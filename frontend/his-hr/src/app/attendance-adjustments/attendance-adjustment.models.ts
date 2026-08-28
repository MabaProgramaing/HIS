/** `value` must match GreenLand.Domain.Entities.Hr.AttendanceAdjustmentType; `name` matches its exact enum member name
 * (the API returns AdjustmentType.ToString()). `translationKey` maps to `attendanceAdjustments.types.*` in the i18n
 * catalogs. `label` is kept for consumers (e.g. the ESS page) that have not yet moved to the translated lookup. */
export const ADJUSTMENT_TYPES = [
  { value: 1, name: 'MissingPunchCorrection', label: 'Missing Punch Correction', translationKey: 'missingPunchCorrection' },
  { value: 2, name: 'TimeCorrection', label: 'Time Correction', translationKey: 'timeCorrection' },
  { value: 3, name: 'ManualAddition', label: 'Manual Addition', translationKey: 'manualAddition' },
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
