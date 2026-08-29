import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ScorecardFilters, SupplierScorecardReport } from './scorecard.models';

@Injectable({ providedIn: 'root' })
export class ScorecardService {
  private readonly apiClient = inject(ApiClient);

  get(filters: ScorecardFilters): Observable<SupplierScorecardReport> {
    return this.apiClient.get<SupplierScorecardReport>('/inventory/supplier-scorecards', {
      periodStart: filters.periodStart,
      periodEnd: filters.periodEnd,
      supplierId: filters.supplierId ?? undefined,
      onTimeWeight: filters.onTimeWeight ?? undefined,
      qualityWeight: filters.qualityWeight ?? undefined,
      fillRateWeight: filters.fillRateWeight ?? undefined,
    });
  }
}
