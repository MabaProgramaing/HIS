import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateRequisitionRequest, ReplenishmentRecommendation } from './replenishment.models';

/**
 * Replenishment recommendations and the one request they become (spec §11; HIS-076). Nothing here
 * moves stock: the requisition is Inventory's document, and this asks for it.
 */
@Injectable({ providedIn: 'root' })
export class ReplenishmentService {
  private readonly apiClient = inject(ApiClient);

  recommendations(
    pharmacyLocationId: string,
    options: { includeRequested?: boolean; recalculate?: boolean } = {},
  ): Observable<ReplenishmentRecommendation[]> {
    return this.apiClient.get<ReplenishmentRecommendation[]>(`/pharmacy/replenishment/locations/${pharmacyLocationId}`, {
      includeRequested: options.includeRequested ?? undefined,
      recalculate: options.recalculate ?? undefined,
    });
  }

  recalculate(pharmacyLocationId: string): Observable<number> {
    return this.apiClient.post<number>(`/pharmacy/replenishment/recalculate?pharmacyLocationId=${pharmacyLocationId}`, {});
  }

  createRequisition(request: CreateRequisitionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/replenishment/requisitions', request);
  }
}
