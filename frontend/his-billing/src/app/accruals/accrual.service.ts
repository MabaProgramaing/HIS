import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Accrual, CreateAccrualRequest, ReverseAccrualRequest } from './accrual.models';

@Injectable({ providedIn: 'root' })
export class AccrualService {
  private readonly apiClient = inject(ApiClient);

  list(status: string | null = null): Observable<Accrual[]> {
    return this.apiClient.get<Accrual[]>('/billing/accruals', { status: status ?? undefined });
  }

  create(request: CreateAccrualRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/accruals', request, idempotencyKey);
  }

  reverse(id: string, request: ReverseAccrualRequest, idempotencyKey: string): Observable<{ reversalJournalEntryId: string }> {
    return this.apiClient.post<{ reversalJournalEntryId: string }>(`/billing/accruals/${id}/reverse`, request, idempotencyKey);
  }
}
