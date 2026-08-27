import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { TrialBalance } from './trial-balance.models';

@Injectable({ providedIn: 'root' })
export class TrialBalanceService {
  private readonly apiClient = inject(ApiClient);

  get(fiscalPeriodId: string): Observable<TrialBalance> {
    return this.apiClient.get<TrialBalance>('/billing/reports/trial-balance', { fiscalPeriodId });
  }
}
