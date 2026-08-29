import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateWorkforcePlanningScenarioRequest,
  UpdateWorkforcePlanningScenarioRequest,
  WorkforcePlanningScenario,
  WorkforcePlanningScenarioComparison,
} from './scenario.models';

@Injectable({ providedIn: 'root' })
export class WorkforcePlanningScenarioService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive: boolean): Observable<WorkforcePlanningScenario[]> {
    return this.apiClient.get<WorkforcePlanningScenario[]>('/hr/workforce-planning-scenarios', { includeInactive });
  }

  compare(scenarioIds: string[]): Observable<WorkforcePlanningScenarioComparison[]> {
    return this.apiClient.post<WorkforcePlanningScenarioComparison[]>('/hr/workforce-planning-scenarios/compare', { scenarioIds });
  }

  create(request: CreateWorkforcePlanningScenarioRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/workforce-planning-scenarios', request, idempotencyKey);
  }

  update(request: UpdateWorkforcePlanningScenarioRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/workforce-planning-scenarios/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/workforce-planning-scenarios/${id}/active`, { isActive });
  }
}
