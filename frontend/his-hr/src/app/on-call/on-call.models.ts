/** `name` must match the GreenLand.Domain.Entities.Hr.OnCallType enum member exactly -- the API returns Type.ToString().
 * `translationKey` maps to `onCall.types.*` in the i18n catalogs. */
export const ON_CALL_TYPES = [
  { value: 1, name: 'Primary', translationKey: 'primary' },
  { value: 2, name: 'Secondary', translationKey: 'secondary' },
  { value: 3, name: 'Backup', translationKey: 'backup' },
  { value: 4, name: 'Home', translationKey: 'home' },
  { value: 5, name: 'Hospital', translationKey: 'hospital' },
] as const;

export interface OnCallAssignment {
  id: string;
  employeeId: string;
  employeeName: string;
  orgUnitId: string;
  orgUnitName: string;
  type: string;
  priority: number;
  backupEmployeeId: string | null;
  backupEmployeeName: string | null;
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
