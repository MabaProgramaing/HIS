import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddPurchaseOrderLineRequest,
  CreatePurchaseOrderRequest,
  PurchaseOrder,
  PurchaseOrderStatus,
  PurchaseOrderSummary,
  UpdatePurchaseOrderLineRequest,
  UpdatePurchaseOrderRequest,
} from './purchase-order.models';

@Injectable({ providedIn: 'root' })
export class PurchaseOrderService {
  private readonly apiClient = inject(ApiClient);

  list(
    status: PurchaseOrderStatus | null,
    afterId: string | null,
    search: string | null = null,
    supplierId: string | null = null,
    warehouseId: string | null = null,
  ): Observable<PaginatedResponse<PurchaseOrderSummary>> {
    return this.apiClient.get<PaginatedResponse<PurchaseOrderSummary>>('/inventory/purchase-orders', {
      status: status ?? undefined,
      afterId: afterId ?? undefined,
      search: search ?? undefined,
      supplierId: supplierId ?? undefined,
      warehouseId: warehouseId ?? undefined,
    });
  }

  getById(id: string): Observable<PurchaseOrder> {
    return this.apiClient.get<PurchaseOrder>(`/inventory/purchase-orders/${id}`);
  }

  create(request: CreatePurchaseOrderRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/purchase-orders', request, idempotencyKey);
  }

  submit(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/purchase-orders/${id}/submit`, {}, idempotencyKey);
  }

  approve(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/purchase-orders/${id}/approve`, {}, idempotencyKey);
  }

  cancel(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/purchase-orders/${id}/cancel`, {}, idempotencyKey);
  }

  update(request: UpdatePurchaseOrderRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/purchase-orders/${request.id}`, request);
  }

  addLine(request: AddPurchaseOrderLineRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/inventory/purchase-orders/${request.purchaseOrderId}/lines`, request);
  }

  updateLine(request: UpdatePurchaseOrderLineRequest): Observable<void> {
    return this.apiClient.put<void>(
      `/inventory/purchase-orders/${request.purchaseOrderId}/lines/${request.lineId}`,
      request,
    );
  }

  removeLine(purchaseOrderId: string, lineId: string): Observable<void> {
    return this.apiClient.delete<void>(`/inventory/purchase-orders/${purchaseOrderId}/lines/${lineId}`);
  }
}
