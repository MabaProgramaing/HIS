import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateExchangeRateRequest, ExchangeRate } from './exchange-rate.models';

@Injectable({ providedIn: 'root' })
export class ExchangeRateService {
  private readonly apiClient = inject(ApiClient);

  list(currencyCode: string | null = null): Observable<ExchangeRate[]> {
    return this.apiClient.get<ExchangeRate[]>('/billing/exchange-rates', { currencyCode: currencyCode ?? undefined });
  }

  create(request: CreateExchangeRateRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/exchange-rates', request, idempotencyKey);
  }
}
