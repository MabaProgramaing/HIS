import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateKanbanBinRequest,
  CreateParLevelRequest,
  KanbanBin,
  KanbanBinState,
  ReplenishmentMethod,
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
}
