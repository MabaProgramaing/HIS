import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePurchaseOrderRequest, PurchaseOrder, PurchaseOrderStatus, PurchaseOrderSummary } from './purchase-order.models';

@Injectable({ providedIn: 'root' })
export class PurchaseOrderService {
  private readonly apiClient = inject(ApiClient);

  list(
    status: PurchaseOrderStatus | null,
    afterId: string | null,
  ): Observable<PaginatedResponse<PurchaseOrderSummary>> {
    return this.apiClient.get<PaginatedResponse<PurchaseOrderSummary>>('/api/v1/inventory/purchase-orders', {
      status: status ?? undefined,
      afterId: afterId ?? undefined,
    });
  }

  getById(id: string): Observable<PurchaseOrder> {
    return this.apiClient.get<PurchaseOrder>(`/api/v1/inventory/purchase-orders/${id}`);
  }

  create(request: CreatePurchaseOrderRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/api/v1/inventory/purchase-orders', request, idempotencyKey);
  }

  submit(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/api/v1/inventory/purchase-orders/${id}/submit`, {}, idempotencyKey);
  }

  approve(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/api/v1/inventory/purchase-orders/${id}/approve`, {}, idempotencyKey);
  }

  cancel(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/api/v1/inventory/purchase-orders/${id}/cancel`, {}, idempotencyKey);
  }
}
