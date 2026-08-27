/** `value` must match GreenLand.Domain.Entities.Hr.WorkflowStepDecisionType exactly -- sent as an integer (no string converter is configured). */
export const WORKFLOW_STEP_DECISIONS = [
  { value: 1, label: 'Approve' },
  { value: 2, label: 'Reject' },
  { value: 3, label: 'Return for Modification' },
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
