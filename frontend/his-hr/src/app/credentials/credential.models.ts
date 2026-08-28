/** `name` must match the GreenLand.Domain.Entities.Hr.CredentialCategory enum member exactly.
 * `translationKey` maps to `privileges.credentialCategories.*` in the i18n catalogs -- this enum is
 * shared with the privileging feature, which is where that namespace was first introduced. */
export const CREDENTIAL_CATEGORIES = [
  { value: 1, name: 'ProfessionalLicense', translationKey: 'professionalLicense' },
  { value: 2, name: 'ProfessionalRegistration', translationKey: 'professionalRegistration' },
  { value: 3, name: 'UniversityDegree', translationKey: 'universityDegree' },
  { value: 4, name: 'BoardCertification', translationKey: 'boardCertification' },
  { value: 5, name: 'Residency', translationKey: 'residency' },
  { value: 6, name: 'Fellowship', translationKey: 'fellowship' },
  { value: 7, name: 'Specialty', translationKey: 'specialty' },
  { value: 8, name: 'Subspecialty', translationKey: 'subspecialty' },
  { value: 9, name: 'Bls', translationKey: 'bls' },
  { value: 10, name: 'Acls', translationKey: 'acls' },
  { value: 11, name: 'Pals', translationKey: 'pals' },
  { value: 12, name: 'Atls', translationKey: 'atls' },
  { value: 13, name: 'ProfessionalMembership', translationKey: 'professionalMembership' },
  { value: 14, name: 'Other', translationKey: 'other' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CredentialVerificationStatus enum member exactly
 * (this is the credential's own overall status, e.g. Draft/Verified/Expired -- not the PSV workflow status).
 * `translationKey` maps to `credentials.verificationStatuses.*` in the i18n catalogs. */
export const CREDENTIAL_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'PendingVerification', translationKey: 'pendingVerification' },
  { name: 'Verified', translationKey: 'verified' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Expiring', translationKey: 'expiring' },
  { name: 'Expired', translationKey: 'expired' },
  { name: 'Suspended', translationKey: 'suspended' },
  { name: 'Revoked', translationKey: 'revoked' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PsvStatus enum member exactly -- the full set of
 * Primary Source Verification workflow states (Requested -> InProgress -> Verified/Failed).
 * `translationKey` maps to `credentials.psvStatuses.*` in the i18n catalogs. */
export const PSV_STATUSES = [
  { value: 1, name: 'Requested', translationKey: 'requested' },
  { value: 2, name: 'InProgress', translationKey: 'inProgress' },
  { value: 3, name: 'Verified', translationKey: 'verified' },
  { value: 4, name: 'Failed', translationKey: 'failed' },
] as const;

/** The subset of `PSV_STATUSES` that a verification can be *completed* as (spec: `Complete()` only
 * accepts Verified or Failed). `translationKey` maps to `credentials.psvStatuses.*`. */
export const PSV_RESULTS = [
  { value: 3, name: 'Verified', translationKey: 'verified' },
  { value: 4, name: 'Failed', translationKey: 'failed' },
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
