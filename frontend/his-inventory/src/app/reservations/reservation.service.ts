import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateStockReservationRequest,
  IssueReservationRequest,
  ReservationCoverage,
  ReservationStatus,
  ReservationType,
  StockReservation,
} from './reservation.models';

export interface ReservationListFilters {
  status?: ReservationStatus | null;
  type?: ReservationType | null;
  itemId?: string | null;
  warehouseId?: string | null;
}

@Injectable({ providedIn: 'root' })
export class ReservationService {
  private readonly apiClient = inject(ApiClient);

  list(
    search: string | null,
    afterId: string | null,
    filters: ReservationListFilters = {},
  ): Observable<PaginatedResponse<StockReservation>> {
    return this.apiClient.get<PaginatedResponse<StockReservation>>('/inventory/reservations', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      status: filters.status ?? undefined,
      type: filters.type ?? undefined,
      itemId: filters.itemId ?? undefined,
      warehouseId: filters.warehouseId ?? undefined,
    });
  }

  coverage(warehouseId?: string | null): Observable<ReservationCoverage[]> {
    return this.apiClient.get<ReservationCoverage[]>('/inventory/reservations/coverage', {
      warehouseId: warehouseId ?? undefined,
    });
  }

  create(request: CreateStockReservationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/reservations', request, idempotencyKey);
  }

  release(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/reservations/${id}/release`, {}, idempotencyKey);
  }

  issue(id: string, request: IssueReservationRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/reservations/${id}/issue`, request, idempotencyKey);
  }
}
