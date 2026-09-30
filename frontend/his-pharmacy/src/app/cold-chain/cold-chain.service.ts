import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ColdChainDecisionRequest, ColdChainHandoff, ColdChainHandoffRequest, ColdChainReview } from './cold-chain.models';

/**
 * Cold chain in the pharmacy (spec §37; HIS-080). Inventory notices the fridge; this is where the
 * pharmacy decides what it means for the medicines that were in it.
 */
@Injectable({ providedIn: 'root' })
export class ColdChainService {
  private readonly apiClient = inject(ApiClient);

  reviews(options: { pendingOnly?: boolean; warehouseId?: string | null } = {}): Observable<ColdChainReview[]> {
    return this.apiClient.get<ColdChainReview[]>('/pharmacy/cold-chain/reviews', {
      pendingOnly: options.pendingOnly ?? undefined,
      warehouseId: options.warehouseId ?? undefined,
    });
  }

  decide(reviewId: string, request: ColdChainDecisionRequest): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/cold-chain/reviews/${reviewId}/decision`, request);
  }

  handoffs(options: { dispenseId?: string | null; patientId?: string | null } = {}): Observable<ColdChainHandoff[]> {
    return this.apiClient.get<ColdChainHandoff[]>('/pharmacy/cold-chain/handoffs', {
      dispenseId: options.dispenseId ?? undefined,
      patientId: options.patientId ?? undefined,
    });
  }

  recordHandoff(request: ColdChainHandoffRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/cold-chain/handoffs', request);
  }
}
