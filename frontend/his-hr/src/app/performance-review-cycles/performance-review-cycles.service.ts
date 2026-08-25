import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePerformanceReviewCycleRequest, PerformanceReviewCycle, UpdateCycleWeightsRequest } from './performance-review-cycles.models';

@Injectable({ providedIn: 'root' })
export class PerformanceReviewCycleService {
  private readonly apiClient = inject(ApiClient);

  list(status: number | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<PerformanceReviewCycle>> {
    return this.apiClient.get<OffsetPagedResponse<PerformanceReviewCycle>>('/hr/performance-review-cycles', {
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<PerformanceReviewCycle> {
    return this.apiClient.get<PerformanceReviewCycle>(`/hr/performance-review-cycles/${id}`);
  }

  create(request: CreatePerformanceReviewCycleRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/performance-review-cycles', request, idempotencyKey);
  }

  updateWeights(id: string, request: UpdateCycleWeightsRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-review-cycles/${id}/weights`, request);
  }

  activate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-review-cycles/${id}/activate`, {});
  }

  close(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-review-cycles/${id}/close`, {});
  }
}
