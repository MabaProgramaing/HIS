import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ExpiringStockReport,
  InventoryTransaction,
  IssueLine,
  ItemMovementAnalysis,
  PostInventoryTransactionRequest,
  StockAvailability,
  StockBalance,
  StockOverviewLine,
  StockValuationReport,
  WarehouseShortageReport,
} from './ledger.models';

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

  getAvailability(itemId: string, warehouseId: string): Observable<StockAvailability> {
    return this.apiClient.get<StockAvailability>('/inventory/ledger/availability', { itemId, warehouseId });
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

  getWarehouseShortages(warehouseId: string | null = null, search: string | null = null): Observable<WarehouseShortageReport> {
    return this.apiClient.get<WarehouseShortageReport>('/inventory/ledger/shortages', {
      warehouseId: warehouseId ?? undefined,
      search: search ?? undefined,
    });
  }

  getItemMovementAnalysis(itemId: string, monthsBack = 12): Observable<ItemMovementAnalysis> {
    return this.apiClient.get<ItemMovementAnalysis>('/inventory/ledger/item-analysis', { itemId, monthsBack });
  }

  getExpiringStock(warehouseId: string | null = null, withinDays = 90, search: string | null = null): Observable<ExpiringStockReport> {
    return this.apiClient.get<ExpiringStockReport>('/inventory/ledger/expiring-stock', {
      warehouseId: warehouseId ?? undefined,
      withinDays,
      search: search ?? undefined,
    });
  }

  getStockValuation(warehouseId: string | null = null, search: string | null = null): Observable<StockValuationReport> {
    return this.apiClient.get<StockValuationReport>('/inventory/ledger/valuation', {
      warehouseId: warehouseId ?? undefined,
      search: search ?? undefined,
    });
  }

  listIssues(
    filters: {
      fromDate?: string | null;
      toDate?: string | null;
      warehouseId?: string | null;
      itemId?: string | null;
      destinationWarehouseId?: string | null;
      executedBy?: string | null;
    },
    afterId: string | null = null,
    pageSize = 20,
  ): Observable<PaginatedResponse<IssueLine>> {
    return this.apiClient.get<PaginatedResponse<IssueLine>>('/inventory/ledger/issues', {
      fromDate: filters.fromDate ?? undefined,
      toDate: filters.toDate ?? undefined,
      warehouseId: filters.warehouseId ?? undefined,
      itemId: filters.itemId ?? undefined,
      destinationWarehouseId: filters.destinationWarehouseId ?? undefined,
      executedBy: filters.executedBy ?? undefined,
      afterId: afterId ?? undefined,
      pageSize,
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

  correctTransactionReference(
    transactionId: string,
    newReferenceNumber: string | null,
    newReasonCode: string | null,
  ): Observable<void> {
    return this.apiClient.put<void>(`/inventory/ledger/transactions/${transactionId}/reference`, {
      newReferenceNumber,
      newReasonCode,
    });
  }
}
