import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  DoseDisposition,
  DoseReconciliationSummary,
  FirstDoseItem,
  MissedDoseItem,
  RecordDoseDispositionRequest,
} from './doses.models';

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

  /**
   * `GET /pharmacy/doses/first-dose` — every new order whose first dose has not reached the patient,
   * most overdue first. A first dose that is verified, dispensed and then simply never given raises no
   * event at all, which is why this list exists and why a sweep rather than a handler fills it.
   */
  firstDose(
    options: { wardId?: string | null; breachedOnly?: boolean; includeResolved?: boolean } = {},
  ): Observable<FirstDoseItem[]> {
    return this.apiClient.get<FirstDoseItem[]>('/pharmacy/doses/first-dose', {
      wardId: options.wardId ?? undefined,
      breachedOnly: options.breachedOnly ?? false,
      includeResolved: options.includeResolved ?? false,
    });
  }

  /** `GET /pharmacy/doses/missed` — scheduled doses nobody has said anything about. */
  missed(options: { wardId?: string | null; windowMinutes?: number } = {}): Observable<MissedDoseItem[]> {
    return this.apiClient.get<MissedDoseItem[]>('/pharmacy/doses/missed', {
      wardId: options.wardId ?? undefined,
      windowMinutes: options.windowMinutes ?? 0,
    });
  }
}
