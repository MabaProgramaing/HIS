import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AccountForLineRequest, CaseSupply } from './case-supply.models';

/**
 * Medicines supplied to a surgical case (spec §14; HIS-126).
 *
 * The anaesthetic chart is never written from here: it is the clinical narrative and belongs to the
 * anaesthetist. The counts this service sends are the ones somebody counted in the theatre.
 */
@Injectable({ providedIn: 'root' })
export class CaseSupplyService {
  private readonly apiClient = inject(ApiClient);

  forCase(surgeryCaseId: string): Observable<CaseSupply> {
    return this.apiClient.get<CaseSupply>(`/pharmacy/case-supply/${surgeryCaseId}`);
  }

  open(surgeryCaseId: string, pharmacyLocationId: string, notes: string | null = null): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/case-supply', {
      surgeryCaseId,
      pharmacyLocationId,
      notes,
    });
  }

  issue(id: string, medicationProductId: string, quantity: number, stockLotId: string | null = null): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/case-supply/${id}/lines`, {
      medicationProductId,
      quantity,
      stockLotId,
    });
  }

  /** What became of one line. Every figure is counted; none is inferred from the others. */
  account(id: string, lineId: string, request: AccountForLineRequest): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/case-supply/${id}/lines/${lineId}/account`, request);
  }

  /** The count back. A controlled line makes both signatures mandatory, and they must differ. */
  reconcile(id: string, countedByUserId: string | null, witnessUserId: string | null): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/case-supply/${id}/reconcile`, {
      countedByUserId,
      witnessUserId,
    });
  }

  /** Refused while any variance is unexplained. */
  close(id: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/case-supply/${id}/close`, {});
  }
}
