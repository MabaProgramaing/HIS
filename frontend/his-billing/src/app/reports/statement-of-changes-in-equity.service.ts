import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { StatementOfChangesInEquity } from './statement-of-changes-in-equity.models';

@Injectable({ providedIn: 'root' })
export class StatementOfChangesInEquityService {
  private readonly apiClient = inject(ApiClient);

  /** One company's statement when <code>companyId</code> is given (spec §47); all companies together otherwise. */
  get(fiscalPeriodId: string, companyId: string | null = null): Observable<StatementOfChangesInEquity> {
    return this.apiClient.get<StatementOfChangesInEquity>('/billing/reports/statement-of-changes-in-equity', { fiscalPeriodId, companyId: companyId ?? undefined });
  }
}
