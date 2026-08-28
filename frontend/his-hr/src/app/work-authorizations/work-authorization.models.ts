/** `name` must match the GreenLand.Domain.Entities.Hr.WorkAuthorizationType enum member exactly -- the API returns
 * AuthorizationType.ToString(). `translationKey` maps to `workAuthorizations.types.*` in the i18n catalogs. */
export const WORK_AUTHORIZATION_TYPES = [
  { value: 1, name: 'Visa', translationKey: 'visa' },
  { value: 2, name: 'WorkPermit', translationKey: 'workPermit' },
  { value: 3, name: 'ResidencyPermit', translationKey: 'residencyPermit' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.WorkAuthorizationStatus enum member exactly -- the API returns
 * Status.ToString(). `translationKey` maps to `workAuthorizations.statuses.*` in the i18n catalogs. */
export const WORK_AUTHORIZATION_STATUSES = [
  { name: 'Active', translationKey: 'active' },
  { name: 'Expired', translationKey: 'expired' },
  { name: 'Renewed', translationKey: 'renewed' },
  { name: 'Revoked', translationKey: 'revoked' },
] as const;

export interface WorkAuthorization {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  authorizationType: string;
  documentNumber: string;
  issuingAuthority: string;
  sponsorName: string | null;
  issueDate: string | null;
  expirationDate: string | null;
  status: string;
  notes: string | null;
  version: number;
  supersedesWorkAuthorizationId: string | null;
  isCurrentVersion: boolean;
  createdAt: string;
}

export interface CreateWorkAuthorizationRequest {
  employeeId: string;
  authorizationType: number;
  documentNumber: string;
  issuingAuthority: string;
  sponsorName: string | null;
  issueDate: string | null;
  expirationDate: string | null;
  notes: string | null;
}

export interface RenewWorkAuthorizationRequest {
  workAuthorizationId: string;
  authorizationType: number;
  documentNumber: string;
  issuingAuthority: string;
  sponsorName: string | null;
  issueDate: string | null;
  expirationDate: string | null;
  notes: string | null;
}
