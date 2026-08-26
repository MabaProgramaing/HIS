import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddWorkflowStepRequest,
  CreateWorkflowDefinitionRequest,
  WorkflowDefinitionDetail,
  WorkflowDefinitionSummary,
} from './workflow-definitions.models';

@Injectable({ providedIn: 'root' })
export class WorkflowDefinitionsService {
  private readonly apiClient = inject(ApiClient);

  list(entityType: string | null, isActive: boolean | null): Observable<WorkflowDefinitionSummary[]> {
    return this.apiClient.get<WorkflowDefinitionSummary[]>('/hr/workflow-definitions', {
      entityType: entityType ?? undefined,
      isActive: isActive ?? undefined,
    });
  }

  getById(id: string): Observable<WorkflowDefinitionDetail> {
    return this.apiClient.get<WorkflowDefinitionDetail>(`/hr/workflow-definitions/${id}`);
  }

  create(request: CreateWorkflowDefinitionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/workflow-definitions', request, idempotencyKey);
  }

  addStep(definitionId: string, request: AddWorkflowStepRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/workflow-definitions/${definitionId}/steps`, request);
  }

  removeStep(definitionId: string, stepId: string): Observable<void> {
    return this.apiClient.delete<void>(`/hr/workflow-definitions/${definitionId}/steps/${stepId}`);
  }

  activate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/workflow-definitions/${id}/activate`, {});
  }

  deactivate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/workflow-definitions/${id}/deactivate`, {});
  }
}
