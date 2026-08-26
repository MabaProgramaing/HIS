import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CashFlowStatement } from './cash-flow-statement.models';

@Injectable({ providedIn: 'root' })
export class CashFlowStatementService {
  private readonly apiClient = inject(ApiClient);

  get(fiscalPeriodId: string): Observable<CashFlowStatement> {
    return this.apiClient.get<CashFlowStatement>('/billing/reports/cash-flow-statement', { fiscalPeriodId });
  }
}
