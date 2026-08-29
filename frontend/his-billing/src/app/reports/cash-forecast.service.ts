import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CashForecast } from './cash-forecast.models';

@Injectable({ providedIn: 'root' })
export class CashForecastService {
  private readonly apiClient = inject(ApiClient);

  get(asOfDate: string | null = null): Observable<CashForecast> {
    return this.apiClient.get<CashForecast>('/billing/reports/cash-forecast', { asOfDate: asOfDate ?? undefined });
  }
}
