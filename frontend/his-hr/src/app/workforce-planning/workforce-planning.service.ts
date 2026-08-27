import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { WorkforcePlanningSummary } from './workforce-planning.models';

@Injectable({ providedIn: 'root' })
export class WorkforcePlanningService {
  private readonly apiClient = inject(ApiClient);

  getSummary(
    periodStart: string,
    periodEnd: string,
    facilityId: string | null,
    orgUnitId: string | null,
    retirementAge: number,
    retirementRiskWindowYears: number,
  ): Observable<WorkforcePlanningSummary> {
    return this.apiClient.get<WorkforcePlanningSummary>('/hr/workforce-planning/summary', {
      periodStart,
      periodEnd,
      facilityId: facilityId ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
      retirementAge,
      retirementRiskWindowYears,
    });
  }
}
