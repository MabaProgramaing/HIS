export type ProblemStatus = 'Active' | 'Inactive' | 'Resolved' | 'Recurrence' | 'Remission' | 'Unknown';
export type ProblemChronicity = 'Acute' | 'Chronic' | 'Unknown';
export type ProblemCertainty = 'Confirmed' | 'Suspected' | 'RuleOut';

export interface Problem {
  id: string;
  patientId: string;
  encounterId: string | null;
  description: string;
  codeSystem: string | null;
  code: string | null;
  codeDisplay: string | null;
  status: ProblemStatus;
  chronicity: ProblemChronicity;
  certainty: ProblemCertainty;
  onsetDate: string | null;
  resolvedDate: string | null;
  notes: string | null;
  createdAt: string;
}

export interface AddProblemRequest {
  patientId: string;
  description: string | null;
  chronicity: ProblemChronicity;
  certainty: ProblemCertainty;
  encounterId: string | null;
  codeSystem: string | null;
  code: string | null;
  codeDisplay: string | null;
  onsetDate: string | null;
  notes: string | null;
  diagnosisDefinitionId?: string | null;
}

export const PROBLEM_CHRONICITY_OPTIONS: ProblemChronicity[] = ['Acute', 'Chronic', 'Unknown'];
export const PROBLEM_CERTAINTY_OPTIONS: ProblemCertainty[] = ['Confirmed', 'Suspected', 'RuleOut'];
export const PROBLEM_STATUS_OPTIONS: ProblemStatus[] = [
  'Active',
  'Inactive',
  'Resolved',
  'Recurrence',
  'Remission',
  'Unknown',
];
