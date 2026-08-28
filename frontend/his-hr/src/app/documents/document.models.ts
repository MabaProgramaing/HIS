/** `name` must match the GreenLand.Domain.Entities.Hr.DocumentType enum member exactly -- the API returns Type.ToString().
 * `translationKey` maps to `documents.types.*` in the i18n catalogs.
 * `label` is kept (untranslated) for other consumers (e.g. the ESS page) that have not yet been converted to i18n. */
export const DOCUMENT_TYPES = [
  { value: 0, name: 'NationalId', label: 'National ID', translationKey: 'nationalId' },
  { value: 1, name: 'Passport', label: 'Passport', translationKey: 'passport' },
  { value: 2, name: 'EducationalCertificate', label: 'Educational Certificate', translationKey: 'educationalCertificate' },
  { value: 3, name: 'ProfessionalLicense', label: 'Professional License', translationKey: 'professionalLicense' },
  { value: 4, name: 'MedicalReport', label: 'Medical Report', translationKey: 'medicalReport' },
  { value: 5, name: 'VaccinationRecord', label: 'Vaccination Record', translationKey: 'vaccinationRecord' },
  { value: 6, name: 'BackgroundCheck', label: 'Background Check', translationKey: 'backgroundCheck' },
  { value: 7, name: 'Contract', label: 'Contract', translationKey: 'contract' },
  { value: 8, name: 'Photo', label: 'Photo', translationKey: 'photo' },
  { value: 9, name: 'BankDetails', label: 'Bank Details', translationKey: 'bankDetails' },
  { value: 10, name: 'Other', label: 'Other', translationKey: 'other' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ConfidentialityLevel enum member exactly.
 * `translationKey` maps to `documents.confidentialityLevels.*` in the i18n catalogs. */
export const CONFIDENTIALITY_LEVELS = [
  { value: 0, name: 'Public', translationKey: 'public' },
  { value: 1, name: 'Internal', translationKey: 'internal' },
  { value: 2, name: 'Confidential', translationKey: 'confidential' },
  { value: 3, name: 'Restricted', translationKey: 'restricted' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.DocumentVerificationStatus enum member exactly.
 * `translationKey` maps to `documents.verificationStatuses.*` in the i18n catalogs. */
export const VERIFICATION_STATUSES = [
  { value: 0, name: 'Pending', translationKey: 'pending' },
  { value: 1, name: 'Verified', translationKey: 'verified' },
  { value: 2, name: 'Rejected', translationKey: 'rejected' },
] as const;

export interface EmployeeDocument {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  documentType: string;
  documentNumber: string | null;
  issueDate: string | null;
  expiryDate: string | null;
  issuer: string | null;
  country: string | null;
  version: number;
  supersedesDocumentId: string | null;
  isCurrentVersion: boolean;
  verificationStatus: string;
  verifiedBy: string | null;
  verifiedAt: string | null;
  verificationNotes: string | null;
  confidentialityLevel: string;
  fileName: string;
  contentType: string;
  fileSizeBytes: number;
  sha256Hash: string;
  relatedEntityType: string | null;
  relatedEntityId: string | null;
  createdAt: string;
}
