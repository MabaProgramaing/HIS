/** `name` must match GreenLand.Domain.Entities.Hr.WorkflowApprovalMode exactly -- the API returns ApprovalMode.ToString().
 * `translationKey` maps to `workflowDefinitions.detail.approvalModes.*` in the i18n catalogs. */
export const WORKFLOW_APPROVAL_MODES = [
  { value: 1, name: 'Sequential', translationKey: 'sequential' },
  { value: 2, name: 'Parallel', translationKey: 'parallel' },
] as const;

/** `name` must match GreenLand.Domain.Entities.Hr.WorkflowApproverSourceType exactly.
 * `translationKey` maps to `workflowDefinitions.detail.approverSourceTypes.*` in the i18n catalogs. */
export const WORKFLOW_APPROVER_SOURCE_TYPES = [
  { value: 1, name: 'Role', translationKey: 'role' },
  { value: 2, name: 'SpecificUser', translationKey: 'specificEmployee' },
  { value: 3, name: 'ManagerHierarchy', translationKey: 'managerHierarchy' },
  { value: 4, name: 'DepartmentHead', translationKey: 'departmentHead' },
] as const;

/** `name` must match GreenLand.Domain.Entities.Hr.WorkflowStepConditionEffect exactly.
 * `translationKey` maps to `workflowDefinitions.detail.conditionEffects.*` in the i18n catalogs. */
export const WORKFLOW_STEP_CONDITION_EFFECTS = [
  { value: 0, name: 'None', translationKey: 'none' },
  { value: 1, name: 'Skip', translationKey: 'skip' },
  { value: 2, name: 'AutoApprove', translationKey: 'autoApprove' },
  { value: 3, name: 'AutoReject', translationKey: 'autoReject' },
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
