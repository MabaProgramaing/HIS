export const GRIEVANCE_CATEGORIES = [
  { value: 0, label: 'Harassment' },
  { value: 1, label: 'Discrimination' },
  { value: 2, label: 'Workplace Conflict' },
  { value: 3, label: 'Unfair Treatment' },
  { value: 4, label: 'Compensation' },
  { value: 5, label: 'Working Conditions' },
  { value: 6, label: 'Other' },
] as const;

export const CONFIDENTIALITY_LEVELS = [
  { value: 0, label: 'Public' },
  { value: 1, label: 'Internal' },
  { value: 2, label: 'Confidential' },
  { value: 3, label: 'Restricted' },
] as const;

export interface Grievance {
  id: string;
  employeeId: string | null;
  employeeName: string | null;
  isAnonymous: boolean;
  againstEmployeeId: string | null;
  againstEmployeeName: string | null;
  category: string;
  description: string;
  filedDate: string;
  confidentialityLevel: string;
  investigatorId: string | null;
  investigatorName: string | null;
  slaDueDate: string | null;
  status: string;
  escalationReason: string | null;
  escalatedAt: string | null;
  resolutionOutcome: string | null;
  resolutionNotes: string | null;
  resolvedAt: string | null;
  dismissalReason: string | null;
  dismissedAt: string | null;
  isAppealed: boolean;
  appealReason: string | null;
  appealFiledAt: string | null;
  appealOutcome: string | null;
  appealResolvedAt: string | null;
  createdAt: string;
}

export interface GrievanceInvestigationNote {
  id: string;
  grievanceId: string;
  note: string;
  recordedBy: string;
  recordedAt: string;
  createdAt: string;
}

export interface CreateGrievanceRequest {
  employeeId: string | null;
  isAnonymous: boolean;
  againstEmployeeId: string | null;
  category: number;
  description: string;
  filedDate: string;
  confidentialityLevel: number;
}
