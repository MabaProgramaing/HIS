import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateRecallRequest,
  ProductRecall,
  ProductRecallStatus,
  RecallClassification,
  RecallImpact,
  RecallSummary,
} from './recall.models';

export interface RecallListFilters {
  status?: ProductRecallStatus | null;
  classification?: RecallClassification | null;
  itemId?: string | null;
}

@Injectable({ providedIn: 'root' })
export class RecallService {
  private readonly apiClient = inject(ApiClient);

  list(
    search: string | null,
    afterId: string | null,
    filters: RecallListFilters = {},
  ): Observable<PaginatedResponse<ProductRecall>> {
    return this.apiClient.get<PaginatedResponse<ProductRecall>>('/inventory/recalls', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      status: filters.status ?? undefined,
      classification: filters.classification ?? undefined,
      itemId: filters.itemId ?? undefined,
    });
  }

  /** The header figures for the same filters as the list, counted over every page. */
  summary(search: string | null, filters: RecallListFilters = {}): Observable<RecallSummary> {
    return this.apiClient.get<RecallSummary>('/inventory/recalls/summary', {
      search: search ?? undefined,
      status: filters.status ?? undefined,
      classification: filters.classification ?? undefined,
      itemId: filters.itemId ?? undefined,
    });
  }

  getById(id: string): Observable<ProductRecall> {
    return this.apiClient.get<ProductRecall>(`/inventory/recalls/${id}`);
  }

  /** Which batches were pulled, and which patients already received them. */
  getImpact(id: string): Observable<RecallImpact> {
    return this.apiClient.get<RecallImpact>(`/inventory/recalls/${id}/impact`);
  }

  create(request: CreateRecallRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/recalls', request, idempotencyKey);
  }

  activate(id: string, stockLotIds: string[] | null, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/recalls/${id}/activate`, { stockLotIds }, idempotencyKey);
  }

  close(id: string, closureNote: string | null, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/recalls/${id}/close`, { closureNote }, idempotencyKey);
  }

  cancel(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/recalls/${id}/cancel`, {}, idempotencyKey);
  }
}
