import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  PharmacyRecall,
  RecallFollowUp,
  RecallFollowUpStatus,
  RecallReconciliation,
  RecallTraceability,
} from './recall.models';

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

  /** The balance, where it went and every follow-up behind those numbers (spec §39; HIS-096). */
  traceability(productRecallId: string): Observable<RecallTraceability> {
    return this.apiClient.get<RecallTraceability>(`/pharmacy/recalls/${productRecallId}/traceability`);
  }

  /** Takes what is still on the pharmacy's shelves off it. Safe to re-run. */
  quarantine(productRecallId: string, idempotencyKey: string): Observable<number> {
    return this.apiClient.post<number>(`/pharmacy/recalls/${productRecallId}/quarantine`, {}, idempotencyKey);
  }

  close(productRecallId: string, closureNote: string | null): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/recalls/${productRecallId}/close`, { closureNote });
  }

  acknowledge(id: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/recalls/follow-ups/${id}/acknowledge`, {});
  }

  recordOutcome(
    id: string,
    status: RecallFollowUpStatus,
    patientContactReference: string | null,
    evidenceReference: string | null,
    notes: string | null,
    retrievedQuantity: number | null = null,
    attachmentId: string | null = null,
  ): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/recalls/follow-ups/${id}`, {
      status,
      patientContactReference,
      evidenceReference,
      notes,
      retrievedQuantity,
      attachmentId,
    });
  }
}
