import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ConsumptionByDimension,
  ConsumptionDimension,
  ConsumptionDrill,
  ConsumptionReport,
  Movers,
  RecallExposure,
  StockOutExposure,
  OperationalDashboard,
  SafetyDashboard,
  TurnaroundReport,
  WorkloadRow,
} from './analytics.models';

@Injectable({ providedIn: 'root' })
export class AnalyticsService {
  private readonly apiClient = inject(ApiClient);

  operational(pharmacyLocationId: string | null = null): Observable<OperationalDashboard> {
    return this.apiClient.get<OperationalDashboard>('/pharmacy/analytics/operational', {
      pharmacyLocationId: pharmacyLocationId ?? undefined,
    });
  }

  safety(fromDate: string | null = null, toDate: string | null = null): Observable<SafetyDashboard> {
    return this.apiClient.get<SafetyDashboard>('/pharmacy/analytics/safety', {
      fromDate: fromDate ?? undefined,
      toDate: toDate ?? undefined,
    });
  }

  // ---- The rest of §46.3 (HIS-121) -------------------------------------------------------------

  /** The same arithmetic as `consumption`, grouped differently — never a second report. */
  consumptionBy(
    dimension: ConsumptionDimension,
    options: { fromDate?: string; toDate?: string; pharmacyLocationId?: string; controlledOnly?: boolean } = {},
  ): Observable<ConsumptionByDimension> {
    return this.apiClient.get<ConsumptionByDimension>('/pharmacy/analytics/consumption/by', {
      dimension,
      fromDate: options.fromDate ?? undefined,
      toDate: options.toDate ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      controlledOnly: options.controlledOnly ?? false,
      limit: 50,
    });
  }

  movers(options: { fromDate?: string; toDate?: string; pharmacyLocationId?: string } = {}): Observable<Movers> {
    return this.apiClient.get<Movers>('/pharmacy/analytics/consumption/movers', {
      fromDate: options.fromDate ?? undefined,
      toDate: options.toDate ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      count: 10,
    });
  }

  /** The rows behind one cell. Same reader as the figure, so the two cannot disagree. */
  consumptionDrill(
    dimension: ConsumptionDimension,
    groupId: string | null,
    options: { fromDate?: string; toDate?: string; pharmacyLocationId?: string } = {},
  ): Observable<ConsumptionDrill> {
    return this.apiClient.get<ConsumptionDrill>('/pharmacy/analytics/consumption/drill', {
      dimension,
      groupId: groupId ?? undefined,
      fromDate: options.fromDate ?? undefined,
      toDate: options.toDate ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      limit: 200,
    });
  }

  stockOuts(pharmacyLocationId: string | null = null): Observable<StockOutExposure> {
    return this.apiClient.get<StockOutExposure>('/pharmacy/analytics/stock-outs', {
      pharmacyLocationId: pharmacyLocationId ?? undefined,
      limit: 100,
    });
  }

  recallExposure(fromDate: string | null = null, toDate: string | null = null): Observable<RecallExposure> {
    return this.apiClient.get<RecallExposure>('/pharmacy/analytics/recall-exposure', {
      fromDate: fromDate ?? undefined,
      toDate: toDate ?? undefined,
    });
  }

  consumption(
    options: { fromDate?: string; toDate?: string; pharmacyLocationId?: string; controlledOnly?: boolean } = {},
  ): Observable<ConsumptionReport> {
    return this.apiClient.get<ConsumptionReport>('/pharmacy/analytics/consumption', {
      fromDate: options.fromDate ?? undefined,
      toDate: options.toDate ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      controlledOnly: options.controlledOnly ?? false,
      limit: 50,
    });
  }

  turnaround(
    options: { fromDate?: string; toDate?: string; pharmacyLocationId?: string; targetMinutes?: number } = {},
  ): Observable<TurnaroundReport> {
    return this.apiClient.get<TurnaroundReport>('/pharmacy/analytics/turnaround', {
      fromDate: options.fromDate ?? undefined,
      toDate: options.toDate ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      targetMinutes: options.targetMinutes ?? 60,
    });
  }

  workload(options: { fromDate?: string; toDate?: string; byStaff?: boolean } = {}): Observable<WorkloadRow[]> {
    return this.apiClient.get<WorkloadRow[]>('/pharmacy/analytics/workload', {
      fromDate: options.fromDate ?? undefined,
      toDate: options.toDate ?? undefined,
      byStaff: options.byStaff ?? false,
    });
  }
}
