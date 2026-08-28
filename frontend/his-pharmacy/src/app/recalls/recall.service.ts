import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PharmacyRecall, RecallFollowUp, RecallFollowUpStatus, RecallReconciliation } from './recall.models';

@Injectable({ providedIn: 'root' })
export class RecallService {
  private readonly apiClient = inject(ApiClient);

  list(activeOnly = true): Observable<PharmacyRecall[]> {
    return this.apiClient.get<PharmacyRecall[]>('/pharmacy/recalls', { activeOnly, limit: 100 });
  }

  followUps(productRecallId: string, openOnly = false): Observable<RecallFollowUp[]> {
    return this.apiClient.get<RecallFollowUp[]>(`/pharmacy/recalls/${productRecallId}/follow-ups`, { openOnly });
  }

  reconciliation(productRecallId: string): Observable<RecallReconciliation> {
    return this.apiClient.get<RecallReconciliation>(`/pharmacy/recalls/${productRecallId}/reconciliation`);
  }

  generate(productRecallId: string, idempotencyKey: string): Observable<number> {
    return this.apiClient.post<number>(`/pharmacy/recalls/${productRecallId}/follow-ups`, {}, idempotencyKey);
  }

  recordOutcome(
    id: string,
    status: RecallFollowUpStatus,
    patientContactReference: string | null,
    evidenceReference: string | null,
    notes: string | null,
  ): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/recalls/follow-ups/${id}`, {
      status,
      patientContactReference,
      evidenceReference,
      notes,
    });
  }
}
