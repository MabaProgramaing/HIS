/** `value` must match GreenLand.Domain.Entities.Hr.WorkflowStepDecisionType exactly -- sent as an integer (no string converter is configured).
 * `translationKey` maps to `myApprovals.decisions.*` in the i18n catalogs. */
export const WORKFLOW_STEP_DECISIONS = [
  { value: 1, translationKey: 'approve' },
  { value: 2, translationKey: 'reject' },
  { value: 3, translationKey: 'returnForModification' },
] as const;

export interface PendingWorkflowApproval {
  workflowInstanceId: string;
  workflowStepInstanceId: string;
  entityType: string;
  entityId: string;
  workflowDefinitionName: string;
  stepName: string;
  enteredAt: string;
  slaDueAt: string | null;
}

export interface DecideWorkflowStepRequest {
  decision: number;
  comments: string | null;
}

export interface DelegateWorkflowApprovalsRequest {
  delegateEmployeeId: string;
  startDate: string;
  endDate: string;
  reason: string | null;
}
