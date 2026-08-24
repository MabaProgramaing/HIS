/** `name` must match the GreenLand.Domain.Entities.Hr.PreEmploymentCheckStatus enum member exactly. */
export const PRE_EMPLOYMENT_CHECK_STATUSES = [
  { value: 1, name: 'NotStarted', label: 'Not Started' },
  { value: 2, name: 'InProgress', label: 'In Progress' },
  { value: 3, name: 'Passed', label: 'Passed' },
  { value: 4, name: 'Failed', label: 'Failed' },
  { value: 5, name: 'Waived', label: 'Waived' },
  { value: 6, name: 'NotApplicable', label: 'Not Applicable' },
] as const;

export interface PreEmploymentCheck {
  id: string;
  applicationId: string;
  checkType: string;
  status: string;
  verifiedByEmployeeId: string | null;
  verifiedByEmployeeName: string | null;
  verifiedAt: string | null;
  notes: string | null;
}
