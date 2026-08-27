import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ClinicalWorkforceDashboard, ComplianceDashboard, ExecutiveHrDashboard, HrReportSummary, PayrollDashboard } from './dashboard.models';

@Injectable({ providedIn: 'root' })
export class DashboardsService {
  private readonly apiClient = inject(ApiClient);

  getExecutive(periodStart: string, periodEnd: string, facilityId: string | null): Observable<ExecutiveHrDashboard> {
    return this.apiClient.get<ExecutiveHrDashboard>('/hr/dashboards/executive', {
      periodStart,
      periodEnd,
      facilityId: facilityId ?? undefined,
    });
  }

  getExecutiveSummary(periodStart: string, periodEnd: string, facilityId: string | null): Observable<HrReportSummary> {
    return this.apiClient.get<HrReportSummary>('/hr/dashboards/executive/summary', {
      periodStart,
      periodEnd,
      facilityId: facilityId ?? undefined,
    });
  }

  getClinicalWorkforce(periodStart: string, periodEnd: string, facilityId: string | null): Observable<ClinicalWorkforceDashboard> {
    return this.apiClient.get<ClinicalWorkforceDashboard>('/hr/dashboards/clinical-workforce', {
      periodStart,
      periodEnd,
      facilityId: facilityId ?? undefined,
    });
  }

  getPayroll(payrollRunId: string, trendRunCount: number): Observable<PayrollDashboard> {
    return this.apiClient.get<PayrollDashboard>('/hr/dashboards/payroll', { payrollRunId, trendRunCount });
  }

  getCompliance(): Observable<ComplianceDashboard> {
    return this.apiClient.get<ComplianceDashboard>('/hr/dashboards/compliance');
  }
}
