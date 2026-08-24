import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { FppeEvaluation } from './fppe.models';

export interface CreateFppeEvaluationRequest {
  employeeId: string;
  reason: number;
  relatedPrivilegeRequestId: string | null;
  periodStart: string;
  periodEnd: string;
  reviewerId: string;
  requiredCases: number | null;
}

@Injectable({ providedIn: 'root' })
export class FppeService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, pageNumber: number, pageSize = 20): Observable<OffsetPagedResponse<FppeEvaluation>> {
    return this.apiClient.get<OffsetPagedResponse<FppeEvaluation>>('/hr/fppe', { employeeId: employeeId ?? undefined, pageNumber, pageSize });
  }

  create(request: CreateFppeEvaluationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/fppe', request, idempotencyKey);
  }

  recordProgress(id: string, casesReviewed: number, results: string | null, conditions: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/fppe/${id}/progress`, { id, casesReviewed, results, conditions });
  }

  complete(id: string, finalDecision: number, actualPeriodEnd: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/fppe/${id}/complete`, { id, finalDecision, actualPeriodEnd });
  }
}
