import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Account, CreateAccountRequest, ReclassifyAccountCashFlowRequest } from './account.models';

@Injectable({ providedIn: 'root' })
export class AccountService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false, search: string | null = null): Observable<Account[]> {
    return this.apiClient.get<Account[]>('/billing/accounts', {
      includeInactive,
      search: search ?? undefined,
    });
  }

  create(request: CreateAccountRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/accounts', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/accounts/${id}/active`, { isActive });
  }

  reclassifyCashFlow(id: string, request: ReclassifyAccountCashFlowRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/accounts/${id}/cash-flow-classification`, request);
  }
}
