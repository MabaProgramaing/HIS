/** `value` must match GreenLand.Domain.Entities.Hr.OvertimeType. */
export const OVERTIME_TYPES = [
  { value: 1, label: 'Planned' },
  { value: 2, label: 'Unplanned' },
  { value: 3, label: 'Emergency' },
  { value: 4, label: 'Roster' },
  { value: 5, label: 'Holiday' },
  { value: 6, label: 'Night' },
] as const;

export interface OvertimeRequest {
  id: string;
  employeeId: string;
  employeeName: string;
  requestedByEmployeeId: string;
  requestedByEmployeeName: string;
  type: string;
  overtimeDate: string;
  requestedHours: number;
  reason: string | null;
  status: string;
  approverId: string | null;
  approverName: string | null;
  approvalComments: string | null;
  approvedAt: string | null;
  validatedActualMinutes: number | null;
  validatedAt: string | null;
}
