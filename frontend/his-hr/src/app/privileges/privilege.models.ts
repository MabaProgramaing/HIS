import { CREDENTIAL_CATEGORIES } from '../credentials/credential.models';

export { CREDENTIAL_CATEGORIES };

/** `name` must match the GreenLand.Domain.Entities.Hr.PrivilegeType enum member exactly. */
export const PRIVILEGE_TYPES = [
  { value: 1, name: 'Initial', label: 'Initial' },
  { value: 2, name: 'Temporary', label: 'Temporary' },
  { value: 3, name: 'Emergency', label: 'Emergency' },
  { value: 4, name: 'Provisional', label: 'Provisional' },
  { value: 5, name: 'Permanent', label: 'Permanent' },
  { value: 6, name: 'Renewal', label: 'Renewal' },
  { value: 7, name: 'Restricted', label: 'Restricted' },
] as const;

export const PRIVILEGE_REQUEST_STATUSES = ['Draft', 'PendingApproval', 'Approved', 'Rejected', 'Withdrawn'];

export interface ClinicalPrivilege {
  id: string;
  code: string;
  name: string;
  description: string | null;
  specialty: string | null;
  requiredCredentialCategory: string | null;
  isActive: boolean;
}

export interface PrivilegeRequest {
  id: string;
  employeeId: string;
  employeeName: string;
  clinicalPrivilegeId: string;
  clinicalPrivilegeName: string;
  privilegeType: string;
  justification: string;
  supportingEvidence: string | null;
  status: string;
  currentApprovalStage: string | null;
  createdAt: string;
}

export interface PrivilegeApproval {
  id: string;
  privilegeRequestId: string;
  stage: string;
  approverId: string;
  approverName: string;
  decision: string;
  comments: string | null;
  decidedAt: string;
}

export interface PrivilegeHistory {
  id: string;
  employeeId: string;
  employeeName: string;
  clinicalPrivilegeId: string;
  clinicalPrivilegeName: string;
  privilegeRequestId: string | null;
  status: string;
  effectiveFrom: string;
  effectiveTo: string | null;
  restrictions: string | null;
  conditions: string | null;
}
