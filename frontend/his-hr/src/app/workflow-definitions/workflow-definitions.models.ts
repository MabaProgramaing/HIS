/** `name` must match GreenLand.Domain.Entities.Hr.WorkflowApprovalMode exactly -- the API returns ApprovalMode.ToString(). */
export const WORKFLOW_APPROVAL_MODES = [
  { value: 1, name: 'Sequential', label: 'Sequential' },
  { value: 2, name: 'Parallel', label: 'Parallel' },
] as const;

/** `name` must match GreenLand.Domain.Entities.Hr.WorkflowApproverSourceType exactly. */
export const WORKFLOW_APPROVER_SOURCE_TYPES = [
  { value: 1, name: 'Role', label: 'Role' },
  { value: 2, name: 'SpecificUser', label: 'Specific Employee' },
  { value: 3, name: 'ManagerHierarchy', label: 'Manager Hierarchy' },
  { value: 4, name: 'DepartmentHead', label: 'Department Head' },
] as const;

/** `name` must match GreenLand.Domain.Entities.Hr.WorkflowStepConditionEffect exactly. */
export const WORKFLOW_STEP_CONDITION_EFFECTS = [
  { value: 0, name: 'None', label: 'None' },
  { value: 1, name: 'Skip', label: 'Skip' },
  { value: 2, name: 'AutoApprove', label: 'Auto-Approve' },
  { value: 3, name: 'AutoReject', label: 'Auto-Reject' },
] as const;

export interface WorkflowDefinitionSummary {
  id: string;
  key: string;
  name: string;
  description: string | null;
  entityType: string;
  isActive: boolean;
  stepCount: number;
  createdAt: string;
}

export interface WorkflowStepDefinition {
  id: string;
  stepOrder: number;
  name: string;
  approvalMode: string;
  minApprovalsRequired: number;
  approverSourceType: string;
  approverRoleCode: string | null;
  approverUserId: string | null;
  managerHierarchyLevel: number | null;
  slaHours: number | null;
  conditionJson: string | null;
  conditionEffect: string;
}

export interface WorkflowDefinitionDetail {
  id: string;
  key: string;
  name: string;
  description: string | null;
  entityType: string;
  isActive: boolean;
  createdAt: string;
  steps: WorkflowStepDefinition[];
}

export interface CreateWorkflowDefinitionRequest {
  key: string;
  name: string;
  description: string | null;
  entityType: string;
}

export interface AddWorkflowStepRequest {
  stepOrder: number;
  name: string;
  approvalMode: number;
  minApprovalsRequired: number;
  approverSourceType: number;
  approverRoleCode: string | null;
  approverUserId: string | null;
  managerHierarchyLevel: number | null;
  slaHours: number | null;
  conditionJson: string | null;
  conditionEffect: number;
}
