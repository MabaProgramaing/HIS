/** `name` must match the GreenLand.Domain.Entities.Hr.FppeReason enum member exactly.
 * `translationKey` maps to `fppe.reasons.*` in the i18n catalogs. */
export const FPPE_REASONS = [
  { value: 1, name: 'NewPhysician', translationKey: 'newPhysician' },
  { value: 2, name: 'NewPrivilege', translationKey: 'newPrivilege' },
  { value: 3, name: 'NewProcedure', translationKey: 'newProcedure' },
  { value: 4, name: 'PerformanceConcern', translationKey: 'performanceConcern' },
  { value: 5, name: 'AdverseEvent', translationKey: 'adverseEvent' },
  { value: 6, name: 'PeerReview', translationKey: 'peerReview' },
  { value: 7, name: 'CredentialingCommitteeRequest', translationKey: 'credentialingCommitteeRequest' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.FppeFinalDecision enum member exactly.
 * `translationKey` maps to `fppe.finalDecisions.*` in the i18n catalogs. */
export const FPPE_FINAL_DECISIONS = [
  { value: 2, name: 'Passed', translationKey: 'passed' },
  { value: 3, name: 'Failed', translationKey: 'failed' },
  { value: 4, name: 'Extended', translationKey: 'extended' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.FppeStatus enum member exactly.
 * `translationKey` maps to `fppe.statuses.*` in the i18n catalogs. */
export const FPPE_STATUSES = [
  { name: 'InProgress', translationKey: 'inProgress' },
  { name: 'Completed', translationKey: 'completed' },
] as const;

export interface FppeEvaluation {
  id: string;
  employeeId: string;
  employeeName: string;
  reason: string;
  relatedPrivilegeRequestId: string | null;
  periodStart: string;
  periodEnd: string;
  reviewerId: string;
  reviewerName: string;
  requiredCases: number | null;
  casesReviewed: number;
  results: string | null;
  conditions: string | null;
  status: string;
  finalDecision: string;
  createdAt: string;
}
