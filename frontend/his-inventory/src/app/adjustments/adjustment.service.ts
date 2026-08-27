import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateAdjustmentRequest, InventoryAdjustment, InventoryAdjustmentSummary } from './adjustment.models';

@Injectable({ providedIn: 'root' })
export class AdjustmentService {
  private readonly apiClient = inject(ApiClient);

  list(status: string | null = null, warehouseId: string | null = null): Observable<InventoryAdjustmentSummary[]> {
    return this.apiClient.get<InventoryAdjustmentSummary[]>('/inventory/adjustments', {
      status: status ?? undefined,
      warehouseId: warehouseId ?? undefined,
    });
  }

  getById(id: string): Observable<InventoryAdjustment> {
    return this.apiClient.get<InventoryAdjustment>(`/inventory/adjustments/${id}`);
  }

  create(request: CreateAdjustmentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/adjustments', request, idempotencyKey);
  }

  propose(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/adjustments/${id}/propose`, {});
  }

  authorize(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/adjustments/${id}/authorize`, {});
  }

  post(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/adjustments/${id}/post`, {});
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/adjustments/${id}/cancel`, {});
  }
}
