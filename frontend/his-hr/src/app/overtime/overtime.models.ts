/** `value` must match GreenLand.Domain.Entities.Hr.OvertimeType; `label` also matches the raw enum member name returned
 * by the API for `OvertimeRequest.type`. `translationKey` maps to `overtime.types.*` in the i18n catalogs. */
export const OVERTIME_TYPES = [
  { value: 1, label: 'Planned', translationKey: 'planned' },
  { value: 2, label: 'Unplanned', translationKey: 'unplanned' },
  { value: 3, label: 'Emergency', translationKey: 'emergency' },
  { value: 4, label: 'Roster', translationKey: 'roster' },
  { value: 5, label: 'Holiday', translationKey: 'holiday' },
  { value: 6, label: 'Night', translationKey: 'night' },
] as const;

/** `name` must match GreenLand.Domain.Entities.Hr.OvertimeStatus enum member exactly -- the API returns
 * `OvertimeRequest.status` as `Status.ToString()`. `translationKey` maps to `overtime.statuses.*` in the i18n catalogs. */
export const OVERTIME_STATUSES = [
  { value: 1, name: 'Pending', translationKey: 'pending' },
  { value: 2, name: 'Approved', translationKey: 'approved' },
  { value: 3, name: 'Rejected', translationKey: 'rejected' },
  { value: 4, name: 'Validated', translationKey: 'validated' },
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
