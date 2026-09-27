import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { TrialBalance } from './trial-balance.models';

@Injectable({ providedIn: 'root' })
export class TrialBalanceService {
  private readonly apiClient = inject(ApiClient);

  /** One company's statement when <code>companyId</code> is given (spec §47); all companies together otherwise. */
  get(fiscalPeriodId: string, companyId: string | null = null): Observable<TrialBalance> {
    return this.apiClient.get<TrialBalance>('/billing/reports/trial-balance', { fiscalPeriodId, companyId: companyId ?? undefined });
  }
}
