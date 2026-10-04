import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { BillingDataScope, SetBillingDataScopeRequest } from './data-scope.models';

@Injectable({ providedIn: 'root' })
export class DataScopeService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<BillingDataScope[]> {
    return this.apiClient.get<BillingDataScope[]>('/billing/data-scopes');
  }

  /** Sets, or with both null clears, a user's branch/company restriction. */
  set(userId: string, request: SetBillingDataScopeRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/data-scopes/${userId}`, request);
  }
}
