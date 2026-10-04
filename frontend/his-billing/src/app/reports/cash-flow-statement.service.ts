import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CashFlowStatement } from './cash-flow-statement.models';

@Injectable({ providedIn: 'root' })
export class CashFlowStatementService {
  private readonly apiClient = inject(ApiClient);

  /** One company's statement when <code>companyId</code> is given (spec §47); all companies together otherwise. */
  get(fiscalPeriodId: string, companyId: string | null = null): Observable<CashFlowStatement> {
    return this.apiClient.get<CashFlowStatement>('/billing/reports/cash-flow-statement', { fiscalPeriodId, companyId: companyId ?? undefined });
  }
}
