import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { WorkforceCostingReport } from './workforce-costing.models';

@Injectable({ providedIn: 'root' })
export class WorkforceCostingService {
  private readonly apiClient = inject(ApiClient);

  getReport(
    periodStart: string,
    periodEnd: string,
    facilityId: string | null,
    orgUnitId: string | null,
    costCenterId: string | null,
  ): Observable<WorkforceCostingReport> {
    return this.apiClient.get<WorkforceCostingReport>('/hr/workforce-costing/report', {
      periodStart,
      periodEnd,
      facilityId: facilityId ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
      costCenterId: costCenterId ?? undefined,
    });
  }
}
