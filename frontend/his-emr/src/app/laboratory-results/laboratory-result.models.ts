export type LaboratoryDomain = 'Hematology' | 'Chemistry' | 'Microbiology' | 'Serology' | 'Immunology' | 'BloodBank' | 'Cytology' | 'MolecularDiagnostics' | 'Other';

export type LaboratoryResultStatus = 'Preliminary' | 'Final' | 'Corrected' | 'Cancelled' | 'EnteredInError';

export interface LaboratoryResult {
  id: string;
  patientId: string;
  clinicalOrderId: string;
  domain: LaboratoryDomain;
  testName: string;
  panel: string | null;
  specimenInfo: string | null;
  collectedAt: string | null;
  resultedAt: string | null;
  numericResult: number | null;
  textResult: string | null;
  unit: string | null;
  referenceRange: string | null;
  abnormalFlag: boolean;
  criticalFlag: boolean;
  interpretation: string | null;
  status: LaboratoryResultStatus;
  performingLaboratory: string | null;
  verifiedBy: string | null;
  verifiedAt: string | null;
  comments: string | null;
  correctsResultId: string | null;
  criticalAcknowledgedBy: string | null;
  criticalAcknowledgedAt: string | null;
}

export interface RecordLaboratoryResultRequest {
  patientId: string;
  clinicalOrderId: string;
  domain: LaboratoryDomain;
  testName: string | null;
  labTestDefinitionId?: string | null;
  panel: string | null;
  specimenInfo: string | null;
  collectedAt: string | null;
  resultedAt: string | null;
  numericResult: number | null;
  textResult: string | null;
  unit: string | null;
  referenceRange: string | null;
  abnormalFlag: boolean;
  criticalFlag: boolean;
  interpretation: string | null;
  performingLaboratory: string | null;
  comments: string | null;
}

export interface CorrectLaboratoryResultRequest {
  numericResult: number | null;
  textResult: string | null;
  abnormalFlag: boolean;
  criticalFlag: boolean;
  interpretation: string | null;
  comments: string | null;
}

export const LABORATORY_DOMAIN_OPTIONS: LaboratoryDomain[] = [
  'Hematology',
  'Chemistry',
  'Microbiology',
  'Serology',
  'Immunology',
  'BloodBank',
  'Cytology',
  'MolecularDiagnostics',
  'Other',
];

export interface CriticalLabWorklistItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  testName: string;
  numericResult: number | null;
  textResult: string | null;
  unit: string | null;
  resultedAt: string | null;
}
