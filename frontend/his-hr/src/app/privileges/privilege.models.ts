import { CREDENTIAL_CATEGORIES } from '../credentials/credential.models';

export { CREDENTIAL_CATEGORIES };

/** `name` must match the GreenLand.Domain.Entities.Hr.PrivilegeType enum member exactly.
 * `translationKey` maps to `privileges.types.*` in the i18n catalogs. */
export const PRIVILEGE_TYPES = [
  { value: 1, name: 'Initial', translationKey: 'initial' },
  { value: 2, name: 'Temporary', translationKey: 'temporary' },
  { value: 3, name: 'Emergency', translationKey: 'emergency' },
  { value: 4, name: 'Provisional', translationKey: 'provisional' },
  { value: 5, name: 'Permanent', translationKey: 'permanent' },
  { value: 6, name: 'Renewal', translationKey: 'renewal' },
  { value: 7, name: 'Restricted', translationKey: 'restricted' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PrivilegeRequestStatus enum member exactly.
 * `translationKey` maps to `privileges.requestStatuses.*` in the i18n catalogs. */
export const PRIVILEGE_REQUEST_STATUSES = [
  { value: 1, name: 'Draft', translationKey: 'draft' },
  { value: 2, name: 'PendingApproval', translationKey: 'pendingApproval' },
  { value: 3, name: 'Approved', translationKey: 'approved' },
  { value: 4, name: 'Rejected', translationKey: 'rejected' },
  { value: 5, name: 'Withdrawn', translationKey: 'withdrawn' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PrivilegeApprovalStage enum member exactly.
 * `translationKey` maps to `privileges.approvalStages.*` in the i18n catalogs. */
export const PRIVILEGE_APPROVAL_STAGES = [
  { value: 1, name: 'CredentialReview', translationKey: 'credentialReview' },
  { value: 2, name: 'DepartmentHeadReview', translationKey: 'departmentHeadReview' },
  { value: 3, name: 'MedicalDirectorReview', translationKey: 'medicalDirectorReview' },
  { value: 4, name: 'CredentialsCommittee', translationKey: 'credentialsCommittee' },
  { value: 5, name: 'MedicalExecutiveCommittee', translationKey: 'medicalExecutiveCommittee' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ApprovalDecision enum member exactly.
 * `translationKey` maps to `privileges.approvalDecisions.*` in the i18n catalogs. */
export const PRIVILEGE_APPROVAL_DECISIONS = [
  { value: 1, name: 'Approved', translationKey: 'approved' },
  { value: 2, name: 'Rejected', translationKey: 'rejected' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PrivilegeGrantStatus enum member exactly.
 * `translationKey` maps to `privileges.grantStatuses.*` in the i18n catalogs. */
export const PRIVILEGE_GRANT_STATUSES = [
  { value: 1, name: 'Active', translationKey: 'active' },
  { value: 2, name: 'Suspended', translationKey: 'suspended' },
  { value: 3, name: 'Revoked', translationKey: 'revoked' },
  { value: 4, name: 'Expired', translationKey: 'expired' },
] as const;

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
