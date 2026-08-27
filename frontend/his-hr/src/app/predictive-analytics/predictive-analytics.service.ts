import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PredictiveAnalyticsSummary, WorkforceRiskNarrative } from './predictive-analytics.models';

@Injectable({ providedIn: 'root' })
export class PredictiveAnalyticsService {
  private readonly apiClient = inject(ApiClient);

  getSummary(
    facilityId: string | null,
    orgUnitId: string | null,
    turnoverRiskTopN: number,
    credentialRenewalDaysAhead: number,
    payrollAnomalyThresholdPercent: number,
    payrollAnomalyTrailingRunCount: number,
  ): Observable<PredictiveAnalyticsSummary> {
    return this.apiClient.get<PredictiveAnalyticsSummary>('/hr/predictive-analytics/summary', {
      facilityId: facilityId ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
      turnoverRiskTopN,
      credentialRenewalDaysAhead,
      payrollAnomalyThresholdPercent,
      payrollAnomalyTrailingRunCount,
    });
  }

  getSummaryNarrative(
    facilityId: string | null,
    orgUnitId: string | null,
    turnoverRiskTopN: number,
    credentialRenewalDaysAhead: number,
    payrollAnomalyThresholdPercent: number,
    payrollAnomalyTrailingRunCount: number,
  ): Observable<WorkforceRiskNarrative> {
    return this.apiClient.get<WorkforceRiskNarrative>('/hr/predictive-analytics/summary/narrative', {
      facilityId: facilityId ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
      turnoverRiskTopN,
      credentialRenewalDaysAhead,
      payrollAnomalyThresholdPercent,
      payrollAnomalyTrailingRunCount,
    });
  }
}
