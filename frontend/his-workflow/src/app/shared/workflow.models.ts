export type WorkflowTaskStatus = 'Assigned' | 'Claimed' | 'Completed' | 'Cancelled' | 'Expired';
export type WorkflowTaskType = 'Approval' | 'HumanTask';
export type WorkflowInstanceStatus = 'Running' | 'Waiting' | 'Completed' | 'Rejected' | 'Cancelled' | 'Failed';

export interface WorkflowTask {
  id: string;
  workflowInstanceId: string;
  definitionName: string;
  stepKey: string;
  taskType: WorkflowTaskType;
  title: string;
  status: WorkflowTaskStatus;
  priority: 'Low' | 'Normal' | 'High' | 'Critical';
  sourceModule: string;
  sourceEntityType: string;
  sourceEntityId: string;
  createdAt: string;
  dueAt: string | null;
  completedAt: string | null;
  decision: string | null;
  completionComment: string | null;
  deepLink: string | null;
}

export interface WorkflowTaskComment {
  id: string;
  workflowTaskId: string;
  authorUsername: string;
  text: string;
  createdAt: string;
}

export interface WorkflowInstanceSummary {
  id: string;
  definitionCode: string;
  definitionName: string;
  sourceModule: string;
  sourceEntityType: string;
  sourceEntityId: string;
  status: WorkflowInstanceStatus;
  currentStepKey: string | null;
  initiatorUsername: string;
  startedAt: string;
  completedAt: string | null;
}

export interface WorkflowInstanceDetail {
  id: string;
  definitionCode: string;
  definitionName: string;
  definitionVersionNumber: number;
  sourceModule: string;
  sourceEntityType: string;
  sourceEntityId: string;
  businessKey: string;
  status: WorkflowInstanceStatus;
  currentStepKey: string | null;
  contextJson: string;
  initiatorId: string;
  initiatorUsername: string;
  correlationId: string;
  startedAt: string;
  completedAt: string | null;
  terminalReason: string | null;
  steps: WorkflowStepInstance[];
  tasks: WorkflowInstanceTask[];
}

export interface WorkflowStepInstance {
  id: string;
  stepKey: string;
  stepType: string;
  status: string;
  enteredAt: string;
  exitedAt: string | null;
  notes: string | null;
}

export interface WorkflowInstanceTask {
  id: string;
  stepKey: string;
  taskType: WorkflowTaskType;
  title: string;
  status: WorkflowTaskStatus;
  priority: string;
  assigneeUsername: string;
  dueAt: string | null;
  completedAt: string | null;
  decision: string | null;
  completionComment: string | null;
}

export interface WorkflowTimelineEntry {
  eventType: string;
  stepKey: string | null;
  taskId: string | null;
  actorUsername: string | null;
  details: string | null;
  occurredAt: string;
}

export interface WorkflowDefinitionSummary {
  id: string;
  code: string;
  name: string;
  description: string | null;
  sourceModule: string;
  entityType: string;
  isArchived: boolean;
  latestVersionNumber: number;
  latestVersionStatus: string;
  publishedVersionNumber: number | null;
}

export interface WorkflowDefinitionDetail {
  id: string;
  code: string;
  name: string;
  description: string | null;
  sourceModule: string;
  entityType: string;
  isArchived: boolean;
  versions: WorkflowDefinitionVersion[];
}

export interface WorkflowDefinitionVersion {
  id: string;
  versionNumber: number;
  status: string;
  stepsJson: string;
  changeReason: string | null;
  publishedAt: string | null;
  createdAt: string;
}

export interface WorkflowDelegation {
  id: string;
  delegatorId: string;
  delegatorUsername: string;
  delegateId: string;
  delegateUsername: string;
  startsAt: string;
  endsAt: string;
  sourceModule: string | null;
  reason: string | null;
  status: 'Scheduled' | 'Active' | 'Expired' | 'Revoked';
}

export interface WorkflowNotification {
  id: string;
  title: string;
  body: string;
  category: string;
  workflowInstanceId: string | null;
  taskId: string | null;
  deepLink: string | null;
  createdAt: string;
  readAt: string | null;
  titleKey?: string | null;
  bodyKey?: string | null;
  messageParams?: string | null;
}

export type WorkflowTemplateChannel = 'InApp' | 'Email';
export type WorkflowTemplateStatus = 'Draft' | 'Published' | 'Deprecated';

export interface WorkflowTemplateSummary {
  id: string;
  code: string;
  channel: WorkflowTemplateChannel;
  locale: string;
  description: string | null;
  latestVersionNumber: number;
  latestVersionStatus: WorkflowTemplateStatus;
  publishedVersionNumber: number | null;
}

export interface WorkflowTemplateVersion {
  id: string;
  versionNumber: number;
  status: WorkflowTemplateStatus;
  subject: string;
  body: string;
  allowedVariablesCsv: string;
  publishedAt: string | null;
  createdAt: string;
}

export interface WorkflowTemplateDetail {
  id: string;
  code: string;
  channel: WorkflowTemplateChannel;
  locale: string;
  description: string | null;
  versions: WorkflowTemplateVersion[];
}

export interface CreateWorkflowTemplateRequest {
  code: string;
  channel: WorkflowTemplateChannel;
  locale: string;
  description: string | null;
  subject: string;
  body: string;
  allowedVariablesCsv: string;
}
