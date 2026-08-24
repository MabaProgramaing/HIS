import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { OppeEvaluation } from './oppe.models';

@Injectable({ providedIn: 'root' })
export class OppeService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, pageNumber: number, pageSize = 20): Observable<OffsetPagedResponse<OppeEvaluation>> {
    return this.apiClient.get<OffsetPagedResponse<OppeEvaluation>>('/hr/oppe', { employeeId: employeeId ?? undefined, pageNumber, pageSize });
  }

  create(
    employeeId: string,
    periodStart: string,
    periodEnd: string,
    metricsSummary: string | null,
    notes: string | null,
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/oppe', { employeeId, periodStart, periodEnd, metricsSummary, notes }, idempotencyKey);
  }

  updateMetrics(id: string, metricsSummary: string | null, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/oppe/${id}/metrics`, { id, metricsSummary, notes });
  }

  complete(id: string, reviewerId: string, overallResult: number): Observable<void> {
    return this.apiClient.put<void>(`/hr/oppe/${id}/complete`, { reviewerId, overallResult });
  }
}
