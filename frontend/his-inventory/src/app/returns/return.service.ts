import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateReturnRequest, ReturnTransaction, ReturnTransactionStatus, ReturnType } from './return.models';

export interface ReturnListFilters {
  returnType?: ReturnType | null;
  status?: ReturnTransactionStatus | null;
  itemId?: string | null;
}

@Injectable({ providedIn: 'root' })
export class ReturnService {
  private readonly apiClient = inject(ApiClient);

  list(
    search: string | null,
    afterId: string | null,
    filters: ReturnListFilters = {},
  ): Observable<PaginatedResponse<ReturnTransaction>> {
    return this.apiClient.get<PaginatedResponse<ReturnTransaction>>('/inventory/returns', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      returnType: filters.returnType ?? undefined,
      status: filters.status ?? undefined,
      itemId: filters.itemId ?? undefined,
    });
  }

  getById(id: string): Observable<ReturnTransaction> {
    return this.apiClient.get<ReturnTransaction>(`/inventory/returns/${id}`);
  }

  create(request: CreateReturnRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/returns', request, idempotencyKey);
  }

  post(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/returns/${id}/post`, {}, idempotencyKey);
  }

  cancel(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/returns/${id}/cancel`, {}, idempotencyKey);
  }
}
