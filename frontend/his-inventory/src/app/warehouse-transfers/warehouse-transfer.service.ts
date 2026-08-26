import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateWarehouseTransferRequest, WarehouseTransfer, WarehouseTransferSummary } from './warehouse-transfer.models';

@Injectable({ providedIn: 'root' })
export class WarehouseTransferService {
  private readonly apiClient = inject(ApiClient);

  list(
    warehouseId: string | null,
    afterId: string | null,
    search: string | null = null,
  ): Observable<PaginatedResponse<WarehouseTransferSummary>> {
    return this.apiClient.get<PaginatedResponse<WarehouseTransferSummary>>('/inventory/warehouse-transfers', {
      warehouseId: warehouseId ?? undefined,
      afterId: afterId ?? undefined,
      search: search ?? undefined,
    });
  }

  getById(id: string): Observable<WarehouseTransfer> {
    return this.apiClient.get<WarehouseTransfer>(`/inventory/warehouse-transfers/${id}`);
  }

  create(request: CreateWarehouseTransferRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/warehouse-transfers', request, idempotencyKey);
  }

  void(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/warehouse-transfers/${id}/void`, {}, idempotencyKey);
  }
}
