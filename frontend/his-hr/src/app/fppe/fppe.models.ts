/** `name` must match the GreenLand.Domain.Entities.Hr.FppeReason enum member exactly. */
export const FPPE_REASONS = [
  { value: 1, name: 'NewPhysician', label: 'New Physician' },
  { value: 2, name: 'NewPrivilege', label: 'New Privilege' },
  { value: 3, name: 'NewProcedure', label: 'New Procedure' },
  { value: 4, name: 'PerformanceConcern', label: 'Performance Concern' },
  { value: 5, name: 'AdverseEvent', label: 'Adverse Event' },
  { value: 6, name: 'PeerReview', label: 'Peer Review' },
  { value: 7, name: 'CredentialingCommitteeRequest', label: 'Credentialing Committee Request' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.FppeFinalDecision enum member exactly. */
export const FPPE_FINAL_DECISIONS = [
  { value: 2, name: 'Passed', label: 'Passed' },
  { value: 3, name: 'Failed', label: 'Failed' },
  { value: 4, name: 'Extended', label: 'Extended' },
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
