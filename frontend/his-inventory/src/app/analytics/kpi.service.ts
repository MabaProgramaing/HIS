import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { InventoryKpiReport, KpiFilters } from './kpi.models';

@Injectable({ providedIn: 'root' })
export class KpiService {
  private readonly apiClient = inject(ApiClient);

  get(filters: KpiFilters): Observable<InventoryKpiReport> {
    return this.apiClient.get<InventoryKpiReport>('/inventory/analytics/kpis', {
      periodStart: filters.periodStart,
      periodEnd: filters.periodEnd,
      warehouseId: filters.warehouseId ?? undefined,
      topCount: filters.topCount ?? undefined,
    });
  }
}
