import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { InventoryTransaction, PostInventoryTransactionRequest, StockBalance } from './ledger.models';

@Injectable({ providedIn: 'root' })
export class LedgerService {
  private readonly apiClient = inject(ApiClient);

  listTransactions(
    itemId: string | null,
    warehouseId: string | null,
    afterId: string | null,
  ): Observable<PaginatedResponse<InventoryTransaction>> {
    return this.apiClient.get<PaginatedResponse<InventoryTransaction>>('/api/v1/inventory/ledger/transactions', {
      itemId: itemId ?? undefined,
      warehouseId: warehouseId ?? undefined,
      afterId: afterId ?? undefined,
    });
  }

  getBalance(itemId: string, warehouseId: string): Observable<StockBalance> {
    return this.apiClient.get<StockBalance>('/api/v1/inventory/ledger/balance', { itemId, warehouseId });
  }

  postTransaction(request: PostInventoryTransactionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/api/v1/inventory/ledger/transactions', request, idempotencyKey);
  }

  reverseTransaction(transactionId: string, reasonCode: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(
      `/api/v1/inventory/ledger/transactions/${transactionId}/reverse`,
      { reasonCode },
      idempotencyKey,
    );
  }
}
