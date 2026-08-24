/** `name` must match the GreenLand.Domain.Entities.Hr.DocumentType enum member exactly. */
export const DOCUMENT_TYPES = [
  { value: 0, name: 'NationalId', label: 'National ID' },
  { value: 1, name: 'Passport', label: 'Passport' },
  { value: 2, name: 'EducationalCertificate', label: 'Educational Certificate' },
  { value: 3, name: 'ProfessionalLicense', label: 'Professional License' },
  { value: 4, name: 'MedicalReport', label: 'Medical Report' },
  { value: 5, name: 'VaccinationRecord', label: 'Vaccination Record' },
  { value: 6, name: 'BackgroundCheck', label: 'Background Check' },
  { value: 7, name: 'Contract', label: 'Contract' },
  { value: 8, name: 'Photo', label: 'Photo' },
  { value: 9, name: 'BankDetails', label: 'Bank Details' },
  { value: 10, name: 'Other', label: 'Other' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ConfidentialityLevel enum member exactly. */
export const CONFIDENTIALITY_LEVELS = [
  { value: 0, name: 'Public', label: 'Public' },
  { value: 1, name: 'Internal', label: 'Internal' },
  { value: 2, name: 'Confidential', label: 'Confidential' },
  { value: 3, name: 'Restricted', label: 'Restricted' },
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
