import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateGoodsReceiptRequest,
  GoodsReceipt,
  GoodsReceiptStatus,
  GoodsReceiptSummary,
  ResolveDiscrepancyRequest,
} from './goods-receipt.models';

export interface GoodsReceiptListFilters {
  status?: GoodsReceiptStatus | null;
  purchaseOrderId?: string | null;
  withOpenDiscrepanciesOnly?: boolean | null;
}

@Injectable({ providedIn: 'root' })
export class GoodsReceiptService {
  private readonly apiClient = inject(ApiClient);

  list(
    search: string | null,
    afterId: string | null,
    filters: GoodsReceiptListFilters = {},
  ): Observable<PaginatedResponse<GoodsReceiptSummary>> {
    return this.apiClient.get<PaginatedResponse<GoodsReceiptSummary>>('/inventory/goods-receipts', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      status: filters.status ?? undefined,
      purchaseOrderId: filters.purchaseOrderId ?? undefined,
      withOpenDiscrepanciesOnly: filters.withOpenDiscrepanciesOnly ?? undefined,
    });
  }

  getById(id: string): Observable<GoodsReceipt> {
    return this.apiClient.get<GoodsReceipt>(`/inventory/goods-receipts/${id}`);
  }

  create(request: CreateGoodsReceiptRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/goods-receipts', request, idempotencyKey);
  }

  resolveDiscrepancy(
    id: string,
    discrepancyId: string,
    request: ResolveDiscrepancyRequest,
    idempotencyKey: string,
  ): Observable<void> {
    return this.apiClient.post<void>(
      `/inventory/goods-receipts/${id}/discrepancies/${discrepancyId}/resolve`,
      request,
      idempotencyKey,
    );
  }

  void(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/goods-receipts/${id}/void`, {}, idempotencyKey);
  }
}
