import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateDisposalRequest,
  DisposalReason,
  DisposalRequest,
  DisposalRequestStatus,
  RecordDisposalRequest,
} from './disposal.models';

export interface DisposalListFilters {
  status?: DisposalRequestStatus | null;
  reason?: DisposalReason | null;
  warehouseId?: string | null;
  itemId?: string | null;
}

@Injectable({ providedIn: 'root' })
export class DisposalService {
  private readonly apiClient = inject(ApiClient);

  list(
    search: string | null,
    afterId: string | null,
    filters: DisposalListFilters = {},
  ): Observable<PaginatedResponse<DisposalRequest>> {
    return this.apiClient.get<PaginatedResponse<DisposalRequest>>('/inventory/disposals', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      status: filters.status ?? undefined,
      reason: filters.reason ?? undefined,
      warehouseId: filters.warehouseId ?? undefined,
      itemId: filters.itemId ?? undefined,
    });
  }

  getById(id: string): Observable<DisposalRequest> {
    return this.apiClient.get<DisposalRequest>(`/inventory/disposals/${id}`);
  }

  create(request: CreateDisposalRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/disposals', request, idempotencyKey);
  }

  submit(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/disposals/${id}/submit`, {}, idempotencyKey);
  }

  approve(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/disposals/${id}/approve`, {}, idempotencyKey);
  }

  reject(id: string, reason: string | null, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/disposals/${id}/reject`, { reason }, idempotencyKey);
  }

  /** Posts the write-off. Only valid on an approved request — the goods are gone after this. */
  dispose(id: string, request: RecordDisposalRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/disposals/${id}/dispose`, request, idempotencyKey);
  }

  cancel(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/disposals/${id}/cancel`, {}, idempotencyKey);
  }
}
