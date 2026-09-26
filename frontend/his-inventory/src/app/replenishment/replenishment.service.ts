import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateKanbanBinRequest,
  CreateParLevelRequest,
  KanbanBin,
  KanbanBinState,
  ReplenishmentMethod,
  ReplenishmentSuggestion,
  ReplenishmentSuggestionStatus,
  StockCover,
  StockParLevel,
  UpdateParLevelRequest,
} from './replenishment.models';

export interface ParLevelFilters {
  warehouseId?: string | null;
  itemId?: string | null;
  method?: ReplenishmentMethod | null;
  breachedOnly?: boolean;
  includeInactive?: boolean;
}

@Injectable({ providedIn: 'root' })
export class ReplenishmentService {
  private readonly apiClient = inject(ApiClient);

  listParLevels(filters: ParLevelFilters = {}): Observable<StockParLevel[]> {
    return this.apiClient.get<StockParLevel[]>('/inventory/replenishment/par-levels', {
      warehouseId: filters.warehouseId ?? undefined,
      itemId: filters.itemId ?? undefined,
      method: filters.method ?? undefined,
      breachedOnly: filters.breachedOnly ?? undefined,
      includeInactive: filters.includeInactive ?? undefined,
    });
  }

  /** Days of cover per item and warehouse (HIS-052); `itemIds` narrows it to the rows on screen. */
  stockCover(warehouseId: string | null, itemIds: readonly string[] = []): Observable<StockCover[]> {
    return this.apiClient.get<StockCover[]>('/inventory/replenishment/stock-cover', {
      warehouseId: warehouseId ?? undefined,
      itemIds: itemIds.length > 0 ? [...itemIds] : undefined,
    });
  }

  createParLevel(request: CreateParLevelRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>('/inventory/replenishment/par-levels', request, idempotencyKey);
  }

  updateParLevel(id: string, request: UpdateParLevelRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/replenishment/par-levels/${id}`, request);
  }

  deactivateParLevel(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/replenishment/par-levels/${id}/deactivate`, {}, idempotencyKey);
  }

  listBins(warehouseId: string | null, state: KanbanBinState | null): Observable<KanbanBin[]> {
    return this.apiClient.get<KanbanBin[]>('/inventory/replenishment/kanban-bins', {
      warehouseId: warehouseId ?? undefined,
      state: state ?? undefined,
    });
  }

  createBin(request: CreateKanbanBinRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>('/inventory/replenishment/kanban-bins', request, idempotencyKey);
  }

  /** The kanban signal: this bin ran dry. */
  emptyBin(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/replenishment/kanban-bins/${id}/empty`, {}, idempotencyKey);
  }

  markReplenishing(id: string, requisitionId: string | null, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/inventory/replenishment/kanban-bins/${id}/replenishing`,
      { requisitionId },
      idempotencyKey,
    );
  }

  refillBin(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/replenishment/kanban-bins/${id}/refill`, {}, idempotencyKey);
  }

  // ---- Planning suggestions (spec §19) ----------------------------------------------------------

  /** Recomputes the suggestions. Open ones are replaced; actioned ones are decisions and are kept. */
  generateSuggestions(warehouseId: string | null, idempotencyKey: string): Observable<{ count: number }> {
    const query = warehouseId ? `?warehouseId=${warehouseId}` : '';
    return this.apiClient.post<{ count: number }>(
      `/inventory/replenishment/suggestions/generate${query}`,
      {},
      idempotencyKey,
    );
  }

  listSuggestions(
    warehouseId: string | null,
    status: ReplenishmentSuggestionStatus | null,
  ): Observable<ReplenishmentSuggestion[]> {
    return this.apiClient.get<ReplenishmentSuggestion[]>('/inventory/replenishment/suggestions', {
      warehouseId: warehouseId ?? undefined,
      status: status ?? undefined,
    });
  }

  /** Raises a draft requisition. A suggestion is never itself a purchase commitment (spec §19.3). */
  acceptSuggestion(
    id: string,
    facilityId: string,
    overrideQuantity: number | null,
    overrideReason: string | null,
    idempotencyKey: string,
  ): Observable<{ requisitionId: string }> {
    return this.apiClient.post<{ requisitionId: string }>(
      `/inventory/replenishment/suggestions/${id}/accept`,
      { facilityId, overrideQuantity, overrideReason },
      idempotencyKey,
    );
  }

  dismissSuggestion(id: string, reason: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/inventory/replenishment/suggestions/${id}/dismiss`,
      { reason },
      idempotencyKey,
    );
  }
}
