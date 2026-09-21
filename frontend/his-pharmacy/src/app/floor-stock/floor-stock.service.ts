import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  FloorStockList,
  FloorStockReplenishment,
  FloorStockReplenishmentMethod,
  FloorStockStatus,
  SaveFloorStockListRequest,
} from './floor-stock.models';

/**
 * Ward floor stock (spec §38; HIS-078). Every quantity here comes from Inventory — the list says what
 * a ward may hold, the status says what it holds, and a top-up is a real transfer.
 */
@Injectable({ providedIn: 'root' })
export class FloorStockService {
  private readonly apiClient = inject(ApiClient);

  lists(options: { wardId?: string | null; pharmacyLocationId?: string | null; activeOnly?: boolean } = {}): Observable<FloorStockList[]> {
    return this.apiClient.get<FloorStockList[]>('/pharmacy/floor-stock/lists', {
      wardId: options.wardId ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      activeOnly: options.activeOnly ?? undefined,
    });
  }

  saveList(request: SaveFloorStockListRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/floor-stock/lists', request);
  }

  status(floorStockListId: string): Observable<FloorStockStatus> {
    return this.apiClient.get<FloorStockStatus>(`/pharmacy/floor-stock/lists/${floorStockListId}/status`);
  }

  replenish(
    floorStockListId: string,
    request: { method?: FloorStockReplenishmentMethod | null; onlyProductIds?: string[] | null; notes?: string | null } = {},
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/floor-stock/lists/${floorStockListId}/replenish`, request);
  }

  replenishments(options: { floorStockListId?: string | null; wardId?: string | null; openOnly?: boolean } = {}): Observable<FloorStockReplenishment[]> {
    return this.apiClient.get<FloorStockReplenishment[]>('/pharmacy/floor-stock/replenishments', {
      floorStockListId: options.floorStockListId ?? undefined,
      wardId: options.wardId ?? undefined,
      openOnly: options.openOnly ?? undefined,
    });
  }

  confirmReceipt(replenishmentId: string, request: { witnessUserId?: string | null; notes?: string | null }): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/floor-stock/replenishments/${replenishmentId}/receipt`, request);
  }
}
