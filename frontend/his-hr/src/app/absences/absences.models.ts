/** `value`/`name` must match GreenLand.Domain.Entities.Hr.AbsenceType exactly -- the API returns AbsenceType.ToString().
 * `translationKey` maps to `absences.types.*` in the i18n catalogs. */
export const ABSENCE_TYPES = [
  { value: 1, name: 'ApprovedLeave', translationKey: 'approvedLeave' },
  { value: 2, name: 'SickLeaveUnconfirmed', translationKey: 'sickLeaveUnconfirmed' },
  { value: 3, name: 'UnauthorizedAbsence', translationKey: 'unauthorizedAbsence' },
  { value: 4, name: 'NoShow', translationKey: 'noShow' },
  { value: 5, name: 'RosterAbsence', translationKey: 'rosterAbsence' },
  { value: 6, name: 'PartialAbsence', translationKey: 'partialAbsence' },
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
