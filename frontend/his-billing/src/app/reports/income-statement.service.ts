import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { IncomeStatement } from './income-statement.models';

@Injectable({ providedIn: 'root' })
export class IncomeStatementService {
  private readonly apiClient = inject(ApiClient);

  /** One company's statement when <code>companyId</code> is given (spec §47); all companies together otherwise. */
  get(fiscalPeriodId: string, companyId: string | null = null): Observable<IncomeStatement> {
    return this.apiClient.get<IncomeStatement>('/billing/reports/income-statement', { fiscalPeriodId, companyId: companyId ?? undefined });
  }
}
