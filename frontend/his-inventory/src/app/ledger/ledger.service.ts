import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { InventoryTransaction, PostInventoryTransactionRequest, StockBalance, StockOverviewLine } from './ledger.models';

@Injectable({ providedIn: 'root' })
export class LedgerService {
  private readonly apiClient = inject(ApiClient);

  listTransactions(
    itemId: string | null,
    warehouseId: string | null,
    afterId: string | null,
  ): Observable<PaginatedResponse<InventoryTransaction>> {
    return this.apiClient.get<PaginatedResponse<InventoryTransaction>>('/inventory/ledger/transactions', {
      itemId: itemId ?? undefined,
      warehouseId: warehouseId ?? undefined,
      afterId: afterId ?? undefined,
    });
  }

  getBalance(itemId: string, warehouseId: string): Observable<StockBalance> {
    return this.apiClient.get<StockBalance>('/inventory/ledger/balance', { itemId, warehouseId });
  }

  getStockOverview(
    search: string | null = null,
    warehouseId: string | null = null,
    excludeZeroBalance = true,
  ): Observable<StockOverviewLine[]> {
    return this.apiClient.get<StockOverviewLine[]>('/inventory/ledger/stock-overview', {
      search: search ?? undefined,
      warehouseId: warehouseId ?? undefined,
      excludeZeroBalance,
    });
  }

  postTransaction(request: PostInventoryTransactionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/ledger/transactions', request, idempotencyKey);
  }

  reverseTransaction(transactionId: string, reasonCode: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(
      `/inventory/ledger/transactions/${transactionId}/reverse`,
      { reasonCode },
      idempotencyKey,
    );
  }
}
