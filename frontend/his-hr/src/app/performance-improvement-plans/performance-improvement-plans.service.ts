import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePerformanceImprovementPlanRequest, PerformanceImprovementPlan } from './performance-improvement-plans.models';

@Injectable({ providedIn: 'root' })
export class PerformanceImprovementPlanService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, outcome: number | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<PerformanceImprovementPlan>> {
    return this.apiClient.get<OffsetPagedResponse<PerformanceImprovementPlan>>('/hr/performance-improvement-plans', {
      employeeId: employeeId ?? undefined,
      outcome: outcome ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<PerformanceImprovementPlan> {
    return this.apiClient.get<PerformanceImprovementPlan>(`/hr/performance-improvement-plans/${id}`);
  }

  create(request: CreatePerformanceImprovementPlanRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/performance-improvement-plans', request, idempotencyKey);
  }

  extend(id: string, newEndDate: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-improvement-plans/${id}/extend`, { newEndDate });
  }

  close(id: string, successful: boolean, closureNotes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-improvement-plans/${id}/close`, { successful, closureNotes });
  }

  addObjective(id: string, description: string, targetDate: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/performance-improvement-plans/${id}/objectives`, { description, targetDate });
  }

  completeObjective(objectiveId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-improvement-plans/objectives/${objectiveId}/complete`, {});
  }
}
