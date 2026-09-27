import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { BalanceSheet } from './balance-sheet.models';

@Injectable({ providedIn: 'root' })
export class BalanceSheetService {
  private readonly apiClient = inject(ApiClient);

  /** One company's statement when <code>companyId</code> is given (spec §47); all companies together otherwise. */
  get(fiscalPeriodId: string, companyId: string | null = null): Observable<BalanceSheet> {
    return this.apiClient.get<BalanceSheet>('/billing/reports/balance-sheet', { fiscalPeriodId, companyId: companyId ?? undefined });
  }
}
