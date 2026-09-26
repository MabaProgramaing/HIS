/** `name` must match the GreenLand.Domain.Entities.Hr.DisciplinarySeverity enum member exactly -- the API returns Severity.ToString().
 * `translationKey` maps to `disciplinaryCases.severities.*` in the i18n catalogs. */
export const DISCIPLINARY_SEVERITIES = [
  { value: 0, name: 'Minor', translationKey: 'minor' },
  { value: 1, name: 'Moderate', translationKey: 'moderate' },
  { value: 2, name: 'Major', translationKey: 'major' },
  { value: 3, name: 'Gross', translationKey: 'gross' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.DisciplinaryActionType enum member exactly -- the API returns ActionType.ToString().
 * `translationKey` maps to `disciplinaryCases.actionTypes.*` in the i18n catalogs. */
export const DISCIPLINARY_ACTION_TYPES = [
  { value: 0, name: 'VerbalWarning', translationKey: 'verbalWarning' },
  { value: 1, name: 'WrittenWarning', translationKey: 'writtenWarning' },
  { value: 2, name: 'FinalWarning', translationKey: 'finalWarning' },
  { value: 3, name: 'Suspension', translationKey: 'suspension' },
  { value: 4, name: 'OtherAction', translationKey: 'otherAction' },
  { value: 5, name: 'Termination', translationKey: 'termination' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.DisciplinaryAppealOutcome enum member exactly -- the API returns AppealOutcome.ToString().
 * `translationKey` maps to `disciplinaryCases.appealOutcomes.*` in the i18n catalogs. */
export const DISCIPLINARY_APPEAL_OUTCOMES = [
  { value: 0, name: 'Upheld', translationKey: 'upheld' },
  { value: 1, name: 'Overturned', translationKey: 'overturned' },
  { value: 2, name: 'Modified', translationKey: 'modified' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.DisciplinaryCaseStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `disciplinaryCases.statuses.*` in the i18n catalogs. */
export const DISCIPLINARY_CASE_STATUSES = [
  { name: 'Reported', translationKey: 'reported' },
  { name: 'UnderInvestigation', translationKey: 'underInvestigation' },
  { name: 'HearingScheduled', translationKey: 'hearingScheduled' },
  { name: 'DecisionMade', translationKey: 'decisionMade' },
  { name: 'Closed', translationKey: 'closed' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.DisciplinaryActionStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `disciplinaryCases.actionStatuses.*` in the i18n catalogs. */
export const DISCIPLINARY_ACTION_STATUSES = [
  { name: 'Proposed', translationKey: 'proposed' },
  { name: 'HrApproved', translationKey: 'hrApproved' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Issued', translationKey: 'issued' },
  { name: 'Appealed', translationKey: 'appealed' },
  { name: 'AppealResolved', translationKey: 'appealResolved' },
] as const;

export interface DisciplinaryCase {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  reportedBy: string;
  incidentDate: string;
  description: string;
  severity: string;
  investigatorId: string | null;
  investigatorName: string | null;
  status: string;
  hearingDate: string | null;
  hearingNotes: string | null;
  decisionSummary: string | null;
  decisionDate: string | null;
  closedAt: string | null;
  closureNotes: string | null;
  createdAt: string;
}

export interface DisciplinaryAction {
  id: string;
  caseId: string;
  actionType: string;
  description: string;
  suspensionStartDate: string | null;
  suspensionEndDate: string | null;
  status: string;
  /** Historical only — the typed name, for actions approved before HIS-179. */
  hrApprovedBy: string | null;
  /** The approving user, for actions approved since HIS-179. */
  hrApprovedByUserId: string | null;
  hrApprovedAt: string | null;
  hrRejectionReason: string | null;
  issuedAt: string | null;
  appealReason: string | null;
  appealFiledAt: string | null;
  appealOutcome: string | null;
  appealNotes: string | null;
  appealResolvedAt: string | null;
  createdAt: string;
}

export interface CreateDisciplinaryCaseRequest {
  employeeId: string;
  reportedBy: string;
  incidentDate: string;
  description: string;
  severity: number;
}
