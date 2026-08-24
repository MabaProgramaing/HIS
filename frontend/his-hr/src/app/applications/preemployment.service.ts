import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PreEmploymentCheck } from './preemployment.models';

@Injectable({ providedIn: 'root' })
export class PreEmploymentService {
  private readonly apiClient = inject(ApiClient);

  listByApplication(applicationId: string): Observable<PreEmploymentCheck[]> {
    return this.apiClient.get<PreEmploymentCheck[]>('/hr/pre-employment-checks', { applicationId });
  }

  initiate(applicationId: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/hr/pre-employment-checks/${applicationId}/initiate`, {}, idempotencyKey);
  }

  recordResult(id: string, status: number, verifiedByEmployeeId: string | null, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/pre-employment-checks/${id}/result`, { status, verifiedByEmployeeId, notes });
  }
}
