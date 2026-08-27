import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CareerDevelopmentGapAnalysis,
  CareerDevelopmentPlan,
  CreateCareerDevelopmentPlanRequest,
  GapRecommendations,
  UpdateCareerDevelopmentPlanRequest,
} from './career-development.models';

@Injectable({ providedIn: 'root' })
export class CareerDevelopmentService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: number | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<CareerDevelopmentPlan>> {
    return this.apiClient.get<OffsetPagedResponse<CareerDevelopmentPlan>>('/hr/career-development-plans', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<CareerDevelopmentPlan> {
    return this.apiClient.get<CareerDevelopmentPlan>(`/hr/career-development-plans/${id}`);
  }

  gapAnalysis(employeeId: string, targetPositionId: string): Observable<CareerDevelopmentGapAnalysis> {
    return this.apiClient.get<CareerDevelopmentGapAnalysis>('/hr/career-development-plans/gap-analysis', { employeeId, targetPositionId });
  }

  gapRecommendations(employeeId: string, targetPositionId: string): Observable<GapRecommendations> {
    return this.apiClient.get<GapRecommendations>('/hr/career-development-plans/gap-analysis/recommendations', {
      employeeId,
      targetPositionId,
    });
  }

  create(request: CreateCareerDevelopmentPlanRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/career-development-plans', request, idempotencyKey);
  }

  update(id: string, request: UpdateCareerDevelopmentPlanRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/career-development-plans/${id}`, request);
  }

  achieve(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/career-development-plans/${id}/achieve`, {});
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/career-development-plans/${id}/cancel`, {});
  }

  addActivity(id: string, description: string, targetDate: string, trainingCourseId: string | null): Observable<string> {
    return this.apiClient.post<string>(`/hr/career-development-plans/${id}/activities`, { description, targetDate, trainingCourseId });
  }

  startActivity(activityId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/career-development-plans/activities/${activityId}/start`, {});
  }

  completeActivity(activityId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/career-development-plans/activities/${activityId}/complete`, {});
  }
}
