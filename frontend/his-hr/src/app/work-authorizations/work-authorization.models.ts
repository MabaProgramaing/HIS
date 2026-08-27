/** `name` must match the GreenLand.Domain.Entities.Hr.WorkAuthorizationType enum member exactly. */
export const WORK_AUTHORIZATION_TYPES = [
  { value: 1, name: 'Visa', label: 'Visa' },
  { value: 2, name: 'WorkPermit', label: 'Work Permit' },
  { value: 3, name: 'ResidencyPermit', label: 'Residency Permit' },
] as const;

export const WORK_AUTHORIZATION_STATUSES = ['Active', 'Expired', 'Renewed', 'Revoked'];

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
