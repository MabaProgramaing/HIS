import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateCurrencyRequest, Currency } from './currency.models';

@Injectable({ providedIn: 'root' })
export class CurrencyService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Currency[]> {
    return this.apiClient.get<Currency[]>('/billing/currencies', { includeInactive });
  }

  create(request: CreateCurrencyRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/currencies', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/currencies/${id}/active`, { isActive });
  }
}
