import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreatePickingStrategyPolicyRequest,
  PickLotSuggestion,
  PickingStrategyPolicy,
  UpdatePickingStrategyPolicyRequest,
} from './picking-policy.models';

@Injectable({ providedIn: 'root' })
export class PickingPolicyService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<PickingStrategyPolicy[]> {
    return this.apiClient.get<PickingStrategyPolicy[]>('/inventory/picking-policies', { includeInactive });
  }

  create(request: CreatePickingStrategyPolicyRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/picking-policies', request, idempotencyKey);
  }

  update(id: string, request: UpdatePickingStrategyPolicyRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/picking-policies/${id}`, request);
  }

  deactivate(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/picking-policies/${id}/deactivate`, {}, idempotencyKey);
  }

  /** What the system would propose right now, with the batches it must not use and why. */
  suggest(itemId: string, warehouseId: string, quantity: number, minimumShelfLifeDays?: number | null): Observable<PickLotSuggestion> {
    return this.apiClient.get<PickLotSuggestion>('/inventory/picking-policies/suggest', {
      itemId,
      warehouseId,
      quantity,
      minimumShelfLifeDays: minimumShelfLifeDays ?? undefined,
    });
  }
}
