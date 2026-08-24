/** `value` must match GreenLand.Domain.Entities.Hr.AbsenceType. */
export const ABSENCE_TYPES = [
  { value: 1, label: 'Approved Leave' },
  { value: 2, label: 'Sick Leave (Unconfirmed)' },
  { value: 3, label: 'Unauthorized Absence' },
  { value: 4, label: 'No Show' },
  { value: 5, label: 'Roster Absence' },
  { value: 6, label: 'Partial Absence' },
] as const;

export interface AbsenceRecord {
  id: string;
  employeeId: string;
  employeeName: string;
  absenceDate: string;
  absenceType: string;
  attendanceRecordId: string | null;
  leaveRequestId: string | null;
  notes: string | null;
  isEscalated: boolean;
  escalatedAt: string | null;
  escalatedBy: string | null;
  escalatedByName: string | null;
  escalationNotes: string | null;
}
