export type DiagnosisType =
  | 'Working'
  | 'Differential'
  | 'Provisional'
  | 'Confirmed'
  | 'RuledOut'
  | 'Final'
  | 'Admission'
  | 'Discharge'
  | 'Primary'
  | 'Secondary'
  | 'Complication'
  | 'Comorbidity';

export type DiagnosisStatus = 'Active' | 'Resolved' | 'RuledOut';

export interface Diagnosis {
  id: string;
  patientId: string;
  encounterId: string;
  problemId: string | null;
  codeSystem: string;
  code: string;
  codeDisplay: string;
  clinicalText: string;
  diagnosisType: DiagnosisType;
  status: DiagnosisStatus;
  providerId: string | null;
  diagnosedAt: string;
}

export interface AddDiagnosisRequest {
  patientId: string;
  encounterId: string;
  codeSystem: string | null;
  code: string | null;
  codeDisplay: string | null;
  clinicalText: string;
  diagnosisType: DiagnosisType;
  problemId: string | null;
  providerId: string | null;
  diagnosisDefinitionId?: string | null;
}

export const DIAGNOSIS_TYPE_OPTIONS: DiagnosisType[] = [
  'Working',
  'Differential',
  'Provisional',
  'Confirmed',
  'RuledOut',
  'Final',
  'Admission',
  'Discharge',
  'Primary',
  'Secondary',
  'Complication',
  'Comorbidity',
];
