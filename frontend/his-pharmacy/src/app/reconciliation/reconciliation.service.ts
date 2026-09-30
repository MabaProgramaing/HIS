import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  MedicationHistoryConfidence,
  MedicationHistorySource,
  MedicationTransitionType,
  ReconciliationAction,
  ReconciliationReview,
} from './reconciliation.models';

/**
 * Pharmacist medication reconciliation (spec §29; HIS-095): the reviews, the history behind them and
 * the decision on each medicine.
 */
@Injectable({ providedIn: 'root' })
export class ReconciliationService {
  private readonly apiClient = inject(ApiClient);

  worklist(transitionType: MedicationTransitionType | null = null, openOnly = true): Observable<ReconciliationReview[]> {
    return this.apiClient.get<ReconciliationReview[]>('/pharmacy/reconciliation/worklist', {
      transitionType: transitionType ?? undefined,
      openOnly,
    });
  }

  forPatient(patientId: string): Observable<ReconciliationReview[]> {
    return this.apiClient.get<ReconciliationReview[]>(`/pharmacy/reconciliation/patients/${patientId}`);
  }

  recordHistory(
    reviewId: string,
    source: MedicationHistorySource,
    confidence: MedicationHistoryConfidence,
    notes: string | null = null,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/reconciliation/${reviewId}/history`, {
      source,
      confidence,
      notes,
    });
  }

  decide(
    itemId: string,
    action: ReconciliationAction,
    reasonItemId: string | null = null,
    notes: string | null = null,
    question: string | null = null,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/reconciliation/items/${itemId}/decision`, {
      action,
      reasonItemId,
      notes,
      question,
    });
  }

  complete(reviewId: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/reconciliation/${reviewId}/complete`, {});
  }
}
