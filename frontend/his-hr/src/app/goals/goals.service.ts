import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateGoalRequest, GoalProgressUpdate, PerformanceGoal, RecordGoalProgressRequest } from './goals.models';

@Injectable({ providedIn: 'root' })
export class GoalService {
  private readonly apiClient = inject(ApiClient);

  list(
    employeeId: string | null,
    cycleId: string | null,
    level: number | null,
    status: number | null,
    pageNumber = 1,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<PerformanceGoal>> {
    return this.apiClient.get<OffsetPagedResponse<PerformanceGoal>>('/hr/goals', {
      employeeId: employeeId ?? undefined,
      cycleId: cycleId ?? undefined,
      level: level ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<PerformanceGoal> {
    return this.apiClient.get<PerformanceGoal>(`/hr/goals/${id}`);
  }

  create(request: CreateGoalRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/goals', request, idempotencyKey);
  }

  activate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/goals/${id}/activate`, {});
  }

  listProgress(id: string): Observable<GoalProgressUpdate[]> {
    return this.apiClient.get<GoalProgressUpdate[]>(`/hr/goals/${id}/progress`);
  }

  recordProgress(id: string, request: RecordGoalProgressRequest): Observable<string> {
    return this.apiClient.post<string>(`/hr/goals/${id}/progress`, request);
  }

  complete(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/goals/${id}/complete`, {});
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/goals/${id}/cancel`, {});
  }

  setManagerRating(id: string, rating: number): Observable<void> {
    return this.apiClient.put<void>(`/hr/goals/${id}/manager-rating`, { rating });
  }

  setEmployeeRating(id: string, rating: number): Observable<void> {
    return this.apiClient.put<void>(`/hr/goals/${id}/employee-rating`, { rating });
  }
}
