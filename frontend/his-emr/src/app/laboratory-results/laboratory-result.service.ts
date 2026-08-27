import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CriticalLabWorklistItem, CorrectLaboratoryResultRequest, LaboratoryResult, RecordLaboratoryResultRequest } from './laboratory-result.models';

@Injectable({ providedIn: 'root' })
export class LaboratoryResultService {
  private readonly apiClient = inject(ApiClient);

  getCriticalWorklist(): Observable<CriticalLabWorklistItem[]> {
    return this.apiClient.get<CriticalLabWorklistItem[]>('/emr/lab-results/critical-worklist');
  }

  listForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<LaboratoryResult>> {
    return this.apiClient.get<PaginatedResponse<LaboratoryResult>>(`/emr/lab-results/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  listForOrder(orderId: string): Observable<LaboratoryResult[]> {
    return this.apiClient.get<LaboratoryResult[]>(`/emr/lab-results/order/${orderId}`);
  }

  record(request: RecordLaboratoryResultRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/lab-results', request, crypto.randomUUID());
  }

  verify(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/lab-results/${id}/verify`, {});
  }

  correct(id: string, request: CorrectLaboratoryResultRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/emr/lab-results/${id}/correction`, request, crypto.randomUUID());
  }

  acknowledgeCritical(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/lab-results/${id}/acknowledge-critical`, {});
  }
}
