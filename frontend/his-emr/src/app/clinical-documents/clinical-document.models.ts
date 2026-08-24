export type ClinicalDocumentType =
  | 'ScannedPaperRecord'
  | 'ConsentDocument'
  | 'ClinicalPhotograph'
  | 'WoundPhotograph'
  | 'ExternalMedicalReport'
  | 'OfficeDocument'
  | 'PdfReport'
  | 'Other';

export type DocumentConfidentialityLevel = 'Normal' | 'Sensitive' | 'Restricted';
export type DocumentVerificationStatus = 'Unverified' | 'Verified';

export interface ClinicalDocument {
  id: string;
  patientId: string;
  encounterId: string | null;
  documentType: ClinicalDocumentType;
  fileName: string;
  contentType: string;
  fileSizeBytes: number;
  checksum: string;
  documentDate: string | null;
  uploadedAt: string;
  uploadedBy: string;
  sourceFacility: string | null;
  sourceProvider: string | null;
  department: string | null;
  description: string | null;
  confidentialityLevel: DocumentConfidentialityLevel;
  diagnosisId: string | null;
  relatedEntityType: string | null;
  relatedEntityId: string | null;
  verificationStatus: DocumentVerificationStatus;
  verifiedBy: string | null;
  verifiedAt: string | null;
  createdAt: string;
}

export const CLINICAL_DOCUMENT_TYPE_OPTIONS: ClinicalDocumentType[] = [
  'ScannedPaperRecord',
  'ConsentDocument',
  'ClinicalPhotograph',
  'WoundPhotograph',
  'ExternalMedicalReport',
  'OfficeDocument',
  'PdfReport',
  'Other',
];

export const DOCUMENT_CONFIDENTIALITY_OPTIONS: DocumentConfidentialityLevel[] = ['Normal', 'Sensitive', 'Restricted'];
