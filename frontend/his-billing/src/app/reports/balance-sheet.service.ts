import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { BalanceSheet } from './balance-sheet.models';

@Injectable({ providedIn: 'root' })
export class BalanceSheetService {
  private readonly apiClient = inject(ApiClient);

  get(fiscalPeriodId: string): Observable<BalanceSheet> {
    return this.apiClient.get<BalanceSheet>('/billing/reports/balance-sheet', { fiscalPeriodId });
  }
}
