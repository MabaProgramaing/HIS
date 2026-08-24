/** `name` must match the GreenLand.Domain.Entities.Hr.CredentialCategory enum member exactly. */
export const CREDENTIAL_CATEGORIES = [
  { value: 1, name: 'ProfessionalLicense', label: 'Professional License' },
  { value: 2, name: 'ProfessionalRegistration', label: 'Professional Registration' },
  { value: 3, name: 'UniversityDegree', label: 'University Degree' },
  { value: 4, name: 'BoardCertification', label: 'Board Certification' },
  { value: 5, name: 'Residency', label: 'Residency' },
  { value: 6, name: 'Fellowship', label: 'Fellowship' },
  { value: 7, name: 'Specialty', label: 'Specialty' },
  { value: 8, name: 'Subspecialty', label: 'Subspecialty' },
  { value: 9, name: 'Bls', label: 'BLS' },
  { value: 10, name: 'Acls', label: 'ACLS' },
  { value: 11, name: 'Pals', label: 'PALS' },
  { value: 12, name: 'Atls', label: 'ATLS' },
  { value: 13, name: 'ProfessionalMembership', label: 'Professional Membership' },
  { value: 14, name: 'Other', label: 'Other' },
] as const;

export const CREDENTIAL_STATUSES = ['Draft', 'PendingVerification', 'Verified', 'Rejected', 'Expiring', 'Expired', 'Suspended', 'Revoked'];

/** `name` must match the GreenLand.Domain.Entities.Hr.PsvStatus enum member exactly. */
export const PSV_RESULTS = [
  { value: 3, name: 'Verified', label: 'Verified' },
  { value: 4, name: 'Failed', label: 'Failed' },
] as const;

export interface Credential {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  category: string;
  credentialNumber: string;
  issuingAuthority: string;
  issuingCountry: string | null;
  issueDate: string | null;
  expiryDate: string | null;
  status: string;
  verifiedBy: string | null;
  verificationDate: string | null;
  verificationMethod: string | null;
  verificationSource: string | null;
  isPrimarySourceVerified: boolean;
  notes: string | null;
  restrictions: string | null;
  version: number;
  supersedesCredentialId: string | null;
  isCurrentVersion: boolean;
  createdAt: string;
}

export interface CredentialVerification {
  id: string;
  credentialId: string;
  status: string;
  requestedBy: string;
  requestedAt: string;
  verificationMethod: string | null;
  verificationSource: string | null;
  evidenceNotes: string | null;
  completedAt: string | null;
}

export interface CredentialDetail {
  credential: Credential;
  verificationHistory: CredentialVerification[];
}

export interface CreateCredentialRequest {
  employeeId: string;
  category: number;
  credentialNumber: string;
  issuingAuthority: string;
  issuingCountry: string | null;
  issueDate: string | null;
  expiryDate: string | null;
  notes: string | null;
  restrictions: string | null;
}

export interface UpdateCredentialRequest {
  id: string;
  category: number;
  credentialNumber: string;
  issuingAuthority: string;
  issuingCountry: string | null;
  issueDate: string | null;
  expiryDate: string | null;
  notes: string | null;
  restrictions: string | null;
}

export interface RenewCredentialRequest {
  credentialId: string;
  credentialNumber: string;
  issuingAuthority: string;
  issuingCountry: string | null;
  issueDate: string | null;
  expiryDate: string | null;
  notes: string | null;
  restrictions: string | null;
}
