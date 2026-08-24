import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ProbationRecordDetail, ProbationRecordSummary, RecordProbationReviewRequest } from './probation.models';

@Injectable({ providedIn: 'root' })
export class ProbationService {
  private readonly apiClient = inject(ApiClient);

  list(
    employeeId: string | null,
    status: string | null,
    openOnly: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<ProbationRecordSummary>> {
    return this.apiClient.get<OffsetPagedResponse<ProbationRecordSummary>>('/hr/probation', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      openOnly,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<ProbationRecordDetail> {
    return this.apiClient.get<ProbationRecordDetail>(`/hr/probation/${id}`);
  }

  start(employeeId: string, contractId: string | null, startDate: string, periodMonths: number, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/probation/start', { employeeId, contractId, startDate, periodMonths }, idempotencyKey);
  }

  recordReview(recordId: string, request: RecordProbationReviewRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/probation/${recordId}/reviews`, request, idempotencyKey);
  }
}
