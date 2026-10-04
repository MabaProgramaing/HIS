export type Laterality = 'NotApplicable' | 'Left' | 'Right' | 'Bilateral';
export type FindingCategory = 'Symptom' | 'Sign' | 'Injury' | 'Deformity' | 'Mass' | 'Wound' | 'Lesion' | 'PostSurgical' | 'CongenitalFinding' | 'Other';
export type FindingSeverity = 'Unknown' | 'Mild' | 'Moderate' | 'Severe';
export type FindingClinicalStatus = 'Active' | 'Improving' | 'Worsening' | 'Resolved' | 'Chronic' | 'Unknown';
export type FindingVerificationStatus = 'Unconfirmed' | 'Provisional' | 'Confirmed' | 'Refuted' | 'EnteredInError';

export interface AnatomicalFinding {
  id: string;
  patientId: string;
  encounterId: string | null;
  anatomicalStructureId: string;
  anatomicalStructureName: string;
  laterality: Laterality;
  position: string | null;
  surface: string | null;
  depth: string | null;
  findingCategory: FindingCategory;
  findingType: string;
  findingTypeItemId: string | null;
  findingTypeName: string | null;
  description: string;
  /** Pain at the site, 0-10 NRS; null when not scored. */
  painScore: number | null;
  swelling: boolean | null;
  rangeOfMotionItemId: string | null;
  rangeOfMotionName: string | null;
  clinicianNotes: string | null;
  severity: FindingSeverity;
  clinicalStatus: FindingClinicalStatus;
  verificationStatus: FindingVerificationStatus;
  codeSystem: string | null;
  code: string | null;
  codeDisplay: string | null;
  suspectedDiagnosisId: string | null;
  confirmedDiagnosisId: string | null;
  onsetDate: string | null;
  resolutionDate: string | null;
  author: string | null;
  createdAt: string;
}

export interface RecordAnatomicalFindingRequest {
  patientId: string;
  anatomicalStructureId: string;
  laterality: Laterality;
  findingCategory: FindingCategory;
  /** The catalog entry; this is what makes the finding searchable. */
  findingTypeItemId: string | null;
  /** The typed term, kept for whatever the catalog has no word for yet. */
  findingType: string;
  description: string;
  severity: FindingSeverity;
  verificationStatus: FindingVerificationStatus;
  encounterId: string | null;
  position: string | null;
  surface: string | null;
  depth: string | null;
  clinicianNotes: string | null;
  codeSystem: string | null;
  code: string | null;
  codeDisplay: string | null;
  onsetDate: string | null;
  /** 0-10 NRS. Optional: only injury-style findings are scored. */
  painScore?: number | null;
  swelling?: boolean | null;
  /** A "range-of-motion" catalog entry. */
  rangeOfMotionItemId?: string | null;
}

export const LATERALITY_OPTIONS: Laterality[] = ['NotApplicable', 'Left', 'Right', 'Bilateral'];
export const FINDING_CATEGORY_OPTIONS: FindingCategory[] = [
  'Symptom', 'Sign', 'Injury', 'Deformity', 'Mass', 'Wound', 'Lesion', 'PostSurgical', 'CongenitalFinding', 'Other',
];
export const FINDING_CLINICAL_STATUS_OPTIONS: FindingClinicalStatus[] = ['Active', 'Improving', 'Worsening', 'Chronic', 'Resolved', 'Unknown'];
export const FINDING_SEVERITY_OPTIONS: FindingSeverity[] = ['Unknown', 'Mild', 'Moderate', 'Severe'];
export const FINDING_VERIFICATION_STATUS_OPTIONS: FindingVerificationStatus[] = [
  'Unconfirmed', 'Provisional', 'Confirmed', 'Refuted', 'EnteredInError',
];
