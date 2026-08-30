import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ConsumptionReport,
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
