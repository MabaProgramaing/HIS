import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AcceptanceDecisionRequest, PharmaceuticalAcceptance, PharmaceuticalAcceptancePolicy } from './acceptance.models';

/**
 * Pharmaceutical acceptance of received medication lots (spec §11; HIS-077). Receiving and its
 * quality inspection stay Inventory's; nothing here changes a quantity except a rejection, which
 * asks Inventory to quarantine the lot.
 */
@Injectable({ providedIn: 'root' })
export class PharmaceuticalAcceptanceService {
  private readonly apiClient = inject(ApiClient);

  list(options: { warehouseId?: string | null; goodsReceiptId?: string | null; pendingOnly?: boolean } = {}): Observable<PharmaceuticalAcceptance[]> {
    return this.apiClient.get<PharmaceuticalAcceptance[]>('/pharmacy/acceptance', {
      warehouseId: options.warehouseId ?? undefined,
      goodsReceiptId: options.goodsReceiptId ?? undefined,
      pendingOnly: options.pendingOnly ?? undefined,
    });
  }

  decide(id: string, request: AcceptanceDecisionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/acceptance/${id}/decision`, request);
  }

  policy(facilityId: string | null = null): Observable<PharmaceuticalAcceptancePolicy> {
    return this.apiClient.get<PharmaceuticalAcceptancePolicy>('/pharmacy/acceptance/policy', {
      facilityId: facilityId ?? undefined,
    });
  }

  savePolicy(policy: Omit<PharmaceuticalAcceptancePolicy, 'id' | 'source'>): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/acceptance/policy', policy);
  }
}
