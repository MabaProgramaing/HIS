import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePerformanceReviewRequest, PerformanceReview, RecordReviewScoresRequest } from './performance-reviews.models';

@Injectable({ providedIn: 'root' })
export class PerformanceReviewService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, cycleId: string | null, status: number | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<PerformanceReview>> {
    return this.apiClient.get<OffsetPagedResponse<PerformanceReview>>('/hr/performance-reviews', {
      employeeId: employeeId ?? undefined,
      cycleId: cycleId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<PerformanceReview> {
    return this.apiClient.get<PerformanceReview>(`/hr/performance-reviews/${id}`);
  }

  create(request: CreatePerformanceReviewRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/performance-reviews', request, idempotencyKey);
  }

  start(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-reviews/${id}/start`, {});
  }

  skipSelfAssessment(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-reviews/${id}/self-assessment/skip`, {});
  }

  completeCalibration(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-reviews/${id}/calibration/complete`, {});
  }

  recordScores(id: string, request: RecordReviewScoresRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-reviews/${id}/scores`, request);
  }

  submit(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-reviews/${id}/submit`, {});
  }

  acknowledge(id: string, employeeComments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/performance-reviews/${id}/acknowledge`, { employeeComments });
  }
}
