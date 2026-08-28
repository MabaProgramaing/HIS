import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { IncomeStatement } from './income-statement.models';

@Injectable({ providedIn: 'root' })
export class IncomeStatementService {
  private readonly apiClient = inject(ApiClient);

  get(fiscalPeriodId: string): Observable<IncomeStatement> {
    return this.apiClient.get<IncomeStatement>('/billing/reports/income-statement', { fiscalPeriodId });
  }
}
