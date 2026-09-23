import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { DoseDisposition, DoseReconciliationSummary, RecordDoseDispositionRequest } from './doses.models';

/**
 * Doses after preparation (spec §25, §27; HIS-094): the doses a ward did not give, and what pharmacy
 * did about each one.
 */
@Injectable({ providedIn: 'root' })
export class DosesService {
  private readonly apiClient = inject(ApiClient);

  toReconcile(wardId: string | null = null, windowMinutes = 60): Observable<DoseDisposition[]> {
    return this.apiClient.get<DoseDisposition[]>('/pharmacy/doses/reconcile', {
      wardId: wardId ?? undefined,
      windowMinutes,
    });
  }

  recordDisposition(id: string, request: RecordDoseDispositionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/doses/${id}/disposition`, request);
  }

  summary(pharmacyOrderId: string): Observable<DoseReconciliationSummary> {
    return this.apiClient.get<DoseReconciliationSummary>(`/pharmacy/doses/orders/${pharmacyOrderId}/summary`);
  }
}
