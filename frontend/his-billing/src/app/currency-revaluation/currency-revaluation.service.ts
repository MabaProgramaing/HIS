import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CurrencyRevaluation, RunCurrencyRevaluationRequest } from './currency-revaluation.models';

@Injectable({ providedIn: 'root' })
export class CurrencyRevaluationService {
  private readonly apiClient = inject(ApiClient);

  list(accountId: string | null = null): Observable<CurrencyRevaluation[]> {
    return this.apiClient.get<CurrencyRevaluation[]>('/billing/currency-revaluations', { accountId: accountId ?? undefined });
  }

  run(request: RunCurrencyRevaluationRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>('/billing/currency-revaluations', request, idempotencyKey);
  }
}
