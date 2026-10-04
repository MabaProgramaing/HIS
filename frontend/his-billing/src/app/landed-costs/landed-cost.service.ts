import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  LandedCostAllocation,
  LandedCostAllocationStatus,
  LandedCostAllocationSummary,
  LandedCostDraftRequest,
  LandedCostReceiptCandidate,
} from './landed-cost.models';

/** Landed cost (spec §131-132): a shipment's additional charges allocated across its goods receipt lines. */
@Injectable({ providedIn: 'root' })
export class LandedCostService {
  private readonly apiClient = inject(ApiClient);

  list(status: LandedCostAllocationStatus | null = null): Observable<LandedCostAllocationSummary[]> {
    return this.apiClient.get<LandedCostAllocationSummary[]>('/billing/landed-costs', { status: status ?? undefined });
  }

  get(id: string): Observable<LandedCostAllocation> {
    return this.apiClient.get<LandedCostAllocation>(`/billing/landed-costs/${id}`);
  }

  receiptCandidates(search: string | null = null): Observable<LandedCostReceiptCandidate[]> {
    return this.apiClient.get<LandedCostReceiptCandidate[]>('/billing/landed-costs/receipt-candidates', { search: search ?? undefined });
  }

  preview(request: LandedCostDraftRequest): Observable<LandedCostAllocation> {
    return this.apiClient.post<LandedCostAllocation>('/billing/landed-costs/preview', request);
  }

  create(request: LandedCostDraftRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/landed-costs', request, idempotencyKey);
  }

  post(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/landed-costs/${id}/post`, {});
  }

  /** Takes a posted landed cost back out of the batches' cost with a reversing entry dated today. */
  reverse(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/landed-costs/${id}/reverse`, {});
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/landed-costs/${id}/cancel`, {});
  }
}
