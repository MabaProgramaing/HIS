/** `name` must match the GreenLand.Domain.Entities.Hr.CallBackStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `callBack.statuses.*` in the i18n catalogs. */
export const CALL_BACK_STATUSES = [
  { name: 'Pending', translationKey: 'pending' },
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
] as const;

export interface CallBackEvent {
  id: string;
  employeeId: string;
  employeeName: string;
  callTime: string;
  calledByEmployeeId: string;
  calledByEmployeeName: string;
  reason: string;
  arrivalAt: string | null;
  departureAt: string | null;
  workedHours: number | null;
  compensation: number | null;
  status: string;
}
