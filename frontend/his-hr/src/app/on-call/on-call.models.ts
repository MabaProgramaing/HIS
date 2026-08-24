/** `value` must match GreenLand.Domain.Entities.Hr.OnCallType. */
export const ON_CALL_TYPES = [
  { value: 1, label: 'Primary' },
  { value: 2, label: 'Secondary' },
  { value: 3, label: 'Backup' },
  { value: 4, label: 'Home' },
  { value: 5, label: 'Hospital' },
] as const;

export interface OnCallAssignment {
  id: string;
  employeeId: string;
  employeeName: string;
  orgUnitId: string;
  orgUnitName: string;
  type: string;
  scheduledStart: string;
  scheduledEnd: string;
}

export interface OnCallActivation {
  id: string;
  onCallAssignmentId: string;
  callTime: string;
  responseTime: string | null;
  arrivalTime: string | null;
  workDurationMinutes: number | null;
  allowance: number | null;
}
