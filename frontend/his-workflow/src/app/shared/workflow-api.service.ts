import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import {
  WorkflowDefinitionDetail,
  WorkflowDefinitionSummary,
  WorkflowDelegation,
  WorkflowInstanceDetail,
  WorkflowInstanceSummary,
  WorkflowNotification,
  WorkflowTask,
  WorkflowTaskComment,
  WorkflowTaskStatus,
  WorkflowTaskType,
  WorkflowTimelineEntry,
  CreateWorkflowTemplateRequest,
  WorkflowTemplateDetail,
  WorkflowTemplateSummary,
} from './workflow.models';

/** One thin gateway per platform area, all under /workflow on the shared API client. */
@Injectable({ providedIn: 'root' })
export class WorkflowApiService {
  private readonly api = inject(ApiClient);

  // Tasks / unified inbox
  listMyTasks(options: {
    status?: WorkflowTaskStatus;
    taskType?: WorkflowTaskType;
    overdueOnly?: boolean;
    pageNumber?: number;
    pageSize?: number;
  }): Observable<OffsetPagedResponse<WorkflowTask>> {
    const params = new URLSearchParams();
    if (options.status) params.set('status', options.status);
    if (options.taskType) params.set('taskType', options.taskType);
    if (options.overdueOnly) params.set('overdueOnly', 'true');
    params.set('pageNumber', String(options.pageNumber ?? 1));
    params.set('pageSize', String(options.pageSize ?? 25));
    return this.api.get<OffsetPagedResponse<WorkflowTask>>(`/workflow/tasks/mine?${params}`);
  }

  getTask(taskId: string): Observable<WorkflowTask> {
    return this.api.get<WorkflowTask>(`/workflow/tasks/${taskId}`);
  }

  approveTask(taskId: string, comment: string | null): Observable<void> {
    return this.api.post<void>(`/workflow/tasks/${taskId}/approve`, { comment });
  }

  rejectTask(taskId: string, comment: string): Observable<void> {
    return this.api.post<void>(`/workflow/tasks/${taskId}/reject`, { comment });
  }

  completeTask(taskId: string, comment: string | null): Observable<void> {
    return this.api.post<void>(`/workflow/tasks/${taskId}/complete`, { comment });
  }

  claimTask(taskId: string): Observable<void> {
    return this.api.post<void>(`/workflow/tasks/${taskId}/claim`, {});
  }

  reassignTask(taskId: string, newAssigneeId: string, reason: string): Observable<void> {
    return this.api.post<void>(`/workflow/tasks/${taskId}/reassign`, { newAssigneeId, reason });
  }

  listTaskComments(taskId: string): Observable<WorkflowTaskComment[]> {
    return this.api.get<WorkflowTaskComment[]>(`/workflow/tasks/${taskId}/comments`);
  }

  addTaskComment(taskId: string, text: string): Observable<{ id: string }> {
    return this.api.post<{ id: string }>(`/workflow/tasks/${taskId}/comments`, { text });
  }

  // Instances
  listInstances(options: {
    definitionCode?: string;
    status?: string;
    pageNumber?: number;
    pageSize?: number;
  }): Observable<OffsetPagedResponse<WorkflowInstanceSummary>> {
    const params = new URLSearchParams();
    if (options.definitionCode) params.set('definitionCode', options.definitionCode);
    if (options.status) params.set('status', options.status);
    params.set('pageNumber', String(options.pageNumber ?? 1));
    params.set('pageSize', String(options.pageSize ?? 25));
    return this.api.get<OffsetPagedResponse<WorkflowInstanceSummary>>(`/workflow/instances?${params}`);
  }

  getInstance(id: string): Observable<WorkflowInstanceDetail> {
    return this.api.get<WorkflowInstanceDetail>(`/workflow/instances/${id}`);
  }

  getTimeline(id: string): Observable<WorkflowTimelineEntry[]> {
    return this.api.get<WorkflowTimelineEntry[]>(`/workflow/instances/${id}/timeline`);
  }

  startInstance(request: {
    definitionCode: string;
    sourceEntityId: string;
    businessKey: string;
    context: Record<string, string> | null;
  }): Observable<{ id: string }> {
    return this.api.post<{ id: string }>('/workflow/instances', request);
  }

  cancelInstance(id: string, reason: string): Observable<void> {
    return this.api.post<void>(`/workflow/instances/${id}/cancel`, { reason });
  }

  // Entity-type catalog
  listEntityTypes(): Observable<{ id: string; sourceModule: string; code: string; displayName: string }[]> {
    return this.api.get<{ id: string; sourceModule: string; code: string; displayName: string }[]>(
      '/workflow/definitions/entity-types');
  }

  createEntityType(sourceModule: string, code: string, displayName: string): Observable<string> {
    return this.api.post<string>('/workflow/definitions/entity-types', { sourceModule, code, displayName });
  }

  // Definitions
  listDefinitions(includeArchived: boolean): Observable<WorkflowDefinitionSummary[]> {
    return this.api.get<WorkflowDefinitionSummary[]>(
      `/workflow/definitions?includeArchived=${includeArchived}`);
  }

  getDefinition(id: string): Observable<WorkflowDefinitionDetail> {
    return this.api.get<WorkflowDefinitionDetail>(`/workflow/definitions/${id}`);
  }

  createDefinition(request: {
    code: string;
    name: string;
    sourceModule: string;
    entityType: string;
    description: string | null;
    stepsJson: string;
  }): Observable<{ id: string }> {
    return this.api.post<{ id: string }>('/workflow/definitions', request);
  }

  updateDraft(id: string, stepsJson: string, changeReason: string | null): Observable<string> {
    return this.api.put<string>(`/workflow/definitions/${id}/draft`, { stepsJson, changeReason });
  }

  validateDraft(id: string): Observable<string[]> {
    return this.api.get<string[]>(`/workflow/definitions/${id}/validation`);
  }

  publishDefinition(id: string): Observable<number> {
    return this.api.post<number>(`/workflow/definitions/${id}/publish`, {});
  }

  // Delegations
  listMyDelegations(): Observable<WorkflowDelegation[]> {
    return this.api.get<WorkflowDelegation[]>('/workflow/delegations/mine');
  }

  listAssignableUsers(): Observable<{ id: string; username: string }[]> {
    return this.api.get<{ id: string; username: string }[]>('/workflow/delegations/assignable-users');
  }

  createDelegation(request: {
    delegateId: string;
    startsAt: string;
    endsAt: string;
    sourceModule: string | null;
    reason: string | null;
  }): Observable<{ id: string }> {
    return this.api.post<{ id: string }>('/workflow/delegations', request);
  }

  revokeDelegation(id: string): Observable<void> {
    return this.api.post<void>(`/workflow/delegations/${id}/revoke`, {});
  }

  // Notifications
  listMyNotifications(unreadOnly: boolean, pageNumber = 1, pageSize = 25):
    Observable<OffsetPagedResponse<WorkflowNotification>> {
    return this.api.get<OffsetPagedResponse<WorkflowNotification>>(
      `/workflow/notifications/mine?unreadOnly=${unreadOnly}&pageNumber=${pageNumber}&pageSize=${pageSize}`);
  }

  markNotificationRead(id: string): Observable<void> {
    return this.api.post<void>(`/workflow/notifications/${id}/read`, {});
  }

  getNotificationPreferences(): Observable<{ category: string; emailEnabled: boolean; locked: boolean }[]> {
    return this.api.get<{ category: string; emailEnabled: boolean; locked: boolean }[]>(
      '/workflow/notifications/preferences');
  }

  setNotificationPreference(category: string, emailEnabled: boolean): Observable<void> {
    return this.api.put<void>('/workflow/notifications/preferences', { category, emailEnabled });
  }

  // Notification templates: versioned subject/body per code, channel and locale.
  listTemplates(): Observable<WorkflowTemplateSummary[]> {
    return this.api.get<WorkflowTemplateSummary[]>('/workflow/templates');
  }

  getTemplate(id: string): Observable<WorkflowTemplateDetail> {
    return this.api.get<WorkflowTemplateDetail>(`/workflow/templates/${id}`);
  }

  createTemplate(request: CreateWorkflowTemplateRequest): Observable<{ id: string }> {
    return this.api.post<{ id: string }>('/workflow/templates', request);
  }

  updateTemplateDraft(id: string, subject: string, body: string, allowedVariablesCsv: string): Observable<string> {
    return this.api.put<string>(`/workflow/templates/${id}/draft`, { subject, body, allowedVariablesCsv });
  }

  publishTemplate(id: string): Observable<number> {
    return this.api.post<number>(`/workflow/templates/${id}/publish`, {});
  }
}
