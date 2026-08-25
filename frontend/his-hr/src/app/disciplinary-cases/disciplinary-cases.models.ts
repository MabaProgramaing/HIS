export const DISCIPLINARY_SEVERITIES = [
  { value: 0, label: 'Minor' },
  { value: 1, label: 'Moderate' },
  { value: 2, label: 'Major' },
  { value: 3, label: 'Gross' },
] as const;

export const DISCIPLINARY_ACTION_TYPES = [
  { value: 0, label: 'Verbal Warning' },
  { value: 1, label: 'Written Warning' },
  { value: 2, label: 'Final Warning' },
  { value: 3, label: 'Suspension' },
  { value: 4, label: 'Other Action' },
  { value: 5, label: 'Termination' },
] as const;

export const DISCIPLINARY_APPEAL_OUTCOMES = [
  { value: 0, label: 'Upheld' },
  { value: 1, label: 'Overturned' },
  { value: 2, label: 'Modified' },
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
  hrApprovedBy: string | null;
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
