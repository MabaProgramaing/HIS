export interface OnboardingTemplateTaskInput {
  taskName: string;
  description: string | null;
  ownerRole: string;
  dueDaysFromStart: number;
  isMandatory: boolean;
  requiredEvidence: string | null;
  sequence: number;
}

export interface OnboardingTemplateTask extends OnboardingTemplateTaskInput {
  id: string;
}

export interface OnboardingTemplateSummary {
  id: string;
  name: string;
  description: string | null;
  jobId: string | null;
  jobName: string | null;
  employeeType: string | null;
  orgUnitId: string | null;
  orgUnitName: string | null;
  facilityId: string | null;
  facilityName: string | null;
  isActive: boolean;
  taskCount: number;
  createdAt: string;
}

export interface OnboardingTemplateDetail {
  id: string;
  name: string;
  description: string | null;
  jobId: string | null;
  jobName: string | null;
  employeeType: string | null;
  orgUnitId: string | null;
  orgUnitName: string | null;
  facilityId: string | null;
  facilityName: string | null;
  isActive: boolean;
  createdAt: string;
  tasks: OnboardingTemplateTask[];
}

export interface CreateOnboardingTemplateRequest {
  name: string;
  description: string | null;
  jobId: string | null;
  employeeType: number | null;
  orgUnitId: string | null;
  facilityId: string | null;
  tasks: OnboardingTemplateTaskInput[];
}

export interface OnboardingTaskInstance {
  id: string;
  taskName: string;
  description: string | null;
  ownerRole: string;
  dueDate: string;
  isMandatory: boolean;
  requiredEvidence: string | null;
  sequence: number;
  status: string;
  completedAt: string | null;
  completedBy: string | null;
  evidenceNote: string | null;
}

export interface OnboardingInstanceSummary {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  templateId: string;
  templateName: string;
  startedOn: string;
  status: string;
  completedAt: string | null;
  totalTaskCount: number;
  completedTaskCount: number;
  createdAt: string;
}

export interface OnboardingInstanceDetail {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  templateId: string;
  templateName: string;
  startedOn: string;
  status: string;
  completedAt: string | null;
  allMandatoryTasksComplete: boolean;
  createdAt: string;
  tasks: OnboardingTaskInstance[];
}
