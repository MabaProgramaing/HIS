/** `value` matches System.DayOfWeek (Sunday = 0). */
export const WEEKDAYS = [
  { value: 0, label: 'Sunday' },
  { value: 1, label: 'Monday' },
  { value: 2, label: 'Tuesday' },
  { value: 3, label: 'Wednesday' },
  { value: 4, label: 'Thursday' },
  { value: 5, label: 'Friday' },
  { value: 6, label: 'Saturday' },
] as const;

export const ROSTER_PERIOD_STATUSES = ['Draft', 'Review', 'Approval', 'Published', 'Modified', 'Locked', 'Closed'];

export interface RosterRequirement {
  id: string;
  orgUnitId: string;
  orgUnitName: string;
  shiftId: string;
  shiftName: string;
  jobId: string;
  jobName: string;
  dayOfWeek: string | null;
  minimumCount: number;
  minimumJobGradeLevel: number | null;
  isActive: boolean;
}

export interface CreateRosterRequirementRequest {
  orgUnitId: string;
  shiftId: string;
  jobId: string;
  dayOfWeek: number | null;
  minimumCount: number;
  minimumJobGradeLevel: number | null;
}

export interface RosterPeriod {
  id: string;
  orgUnitId: string;
  orgUnitName: string;
  periodStart: string;
  periodEnd: string;
  status: string;
  publishedAt: string | null;
  lockedAt: string | null;
  closedAt: string | null;
}

export interface RosterEntry {
  id: string;
  rosterPeriodId: string;
  employeeId: string | null;
  employeeName: string | null;
  shiftId: string;
  shiftCode: string;
  shiftName: string;
  entryDate: string;
  notes: string | null;
}

export interface RosterEntryChangeLog {
  id: string;
  rosterEntryId: string;
  previousEmployeeId: string | null;
  previousEmployeeName: string | null;
  newEmployeeId: string | null;
  newEmployeeName: string | null;
  changeReason: string | null;
  changedAt: string;
}

export interface RosterConflict {
  id: string;
  rosterPeriodId: string;
  rosterEntryId: string | null;
  employeeId: string | null;
  employeeName: string | null;
  type: string;
  severity: string;
  description: string;
  resolvedAt: string | null;
}
