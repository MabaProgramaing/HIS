import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { ApiClient, ApiConfigService } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ReportResultDto } from './report.models';

export interface EmployeeReportParams {
  reportType: number;
  facilityId: string | null;
  orgUnitId: string | null;
  periodStart: string | null;
  periodEnd: string | null;
  pageNumber: number;
  pageSize: number;
}

export interface WorkforceReportParams {
  reportType: number;
  periodStart: string;
  periodEnd: string;
  facilityId: string | null;
  orgUnitId: string | null;
  pageNumber: number;
  pageSize: number;
}

export interface CredentialingReportParams {
  reportType: number;
  orgUnitId: string | null;
  facilityId: string | null;
  daysAhead: number;
  pageNumber: number;
  pageSize: number;
}

export interface AttendanceReportParams {
  reportType: number;
  periodStart: string;
  periodEnd: string;
  orgUnitId: string | null;
  facilityId: string | null;
  pageNumber: number;
  pageSize: number;
}

export interface RosterReportParams {
  reportType: number;
  periodStart: string;
  periodEnd: string;
  orgUnitId: string | null;
  pageNumber: number;
  pageSize: number;
}

export interface LeaveReportParams {
  reportType: number;
  policyYear: number;
  orgUnitId: string | null;
  facilityId: string | null;
  periodStart: string | null;
  periodEnd: string | null;
  daysAhead: number;
  pageNumber: number;
  pageSize: number;
}

export interface PayrollReportParams {
  reportType: number;
  payrollRunId: string;
  costCenterId: string | null;
  pageNumber: number;
  pageSize: number;
}

export interface PerformanceReportParams {
  reportType: number;
  cycleId: string | null;
  orgUnitId: string | null;
  facilityId: string | null;
  highPerformerThreshold: number;
  lowPerformerThreshold: number;
  openPipsOnly: boolean;
  pageNumber: number;
  pageSize: number;
}

export interface TrainingReportParams {
  reportType: number;
  orgUnitId: string | null;
  facilityId: string | null;
  employeeId: string | null;
  courseId: string | null;
  periodStart: string | null;
  periodEnd: string | null;
  daysAhead: number;
  pageNumber: number;
  pageSize: number;
}

type QueryParams = Record<string, string | number | boolean | null | undefined>;

@Injectable({ providedIn: 'root' })
export class ReportsService {
  private readonly apiClient = inject(ApiClient);
  private readonly http = inject(HttpClient);
  private readonly apiConfig = inject(ApiConfigService);

  getEmployeeReport(params: EmployeeReportParams): Observable<ReportResultDto> {
    return this.apiClient.get<ReportResultDto>('/hr/reports/employee', {
      reportType: params.reportType,
      facilityId: params.facilityId ?? undefined,
      orgUnitId: params.orgUnitId ?? undefined,
      periodStart: params.periodStart ?? undefined,
      periodEnd: params.periodEnd ?? undefined,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  getWorkforceReport(params: WorkforceReportParams): Observable<ReportResultDto> {
    return this.apiClient.get<ReportResultDto>('/hr/reports/workforce', {
      reportType: params.reportType,
      periodStart: params.periodStart,
      periodEnd: params.periodEnd,
      facilityId: params.facilityId ?? undefined,
      orgUnitId: params.orgUnitId ?? undefined,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  getCredentialingReport(params: CredentialingReportParams): Observable<ReportResultDto> {
    return this.apiClient.get<ReportResultDto>('/hr/reports/credentialing', {
      reportType: params.reportType,
      orgUnitId: params.orgUnitId ?? undefined,
      facilityId: params.facilityId ?? undefined,
      daysAhead: params.daysAhead,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  getAttendanceReport(params: AttendanceReportParams): Observable<ReportResultDto> {
    return this.apiClient.get<ReportResultDto>('/hr/reports/attendance', {
      reportType: params.reportType,
      periodStart: params.periodStart,
      periodEnd: params.periodEnd,
      orgUnitId: params.orgUnitId ?? undefined,
      facilityId: params.facilityId ?? undefined,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  getRosterReport(params: RosterReportParams): Observable<ReportResultDto> {
    return this.apiClient.get<ReportResultDto>('/hr/reports/roster', {
      reportType: params.reportType,
      periodStart: params.periodStart,
      periodEnd: params.periodEnd,
      orgUnitId: params.orgUnitId ?? undefined,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  getLeaveReport(params: LeaveReportParams): Observable<ReportResultDto> {
    return this.apiClient.get<ReportResultDto>('/hr/reports/leave', {
      reportType: params.reportType,
      policyYear: params.policyYear,
      orgUnitId: params.orgUnitId ?? undefined,
      facilityId: params.facilityId ?? undefined,
      periodStart: params.periodStart ?? undefined,
      periodEnd: params.periodEnd ?? undefined,
      daysAhead: params.daysAhead,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  getPayrollReport(params: PayrollReportParams): Observable<ReportResultDto> {
    return this.apiClient.get<ReportResultDto>('/hr/reports/payroll', {
      reportType: params.reportType,
      payrollRunId: params.payrollRunId,
      costCenterId: params.costCenterId ?? undefined,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  getPerformanceReport(params: PerformanceReportParams): Observable<ReportResultDto> {
    return this.apiClient.get<ReportResultDto>('/hr/reports/performance', {
      reportType: params.reportType,
      cycleId: params.cycleId ?? undefined,
      orgUnitId: params.orgUnitId ?? undefined,
      facilityId: params.facilityId ?? undefined,
      highPerformerThreshold: params.highPerformerThreshold,
      lowPerformerThreshold: params.lowPerformerThreshold,
      openPipsOnly: params.openPipsOnly,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  getTrainingReport(params: TrainingReportParams): Observable<ReportResultDto> {
    return this.apiClient.get<ReportResultDto>('/hr/reports/training', {
      reportType: params.reportType,
      orgUnitId: params.orgUnitId ?? undefined,
      facilityId: params.facilityId ?? undefined,
      employeeId: params.employeeId ?? undefined,
      courseId: params.courseId ?? undefined,
      periodStart: params.periodStart ?? undefined,
      periodEnd: params.periodEnd ?? undefined,
      daysAhead: params.daysAhead,
      pageNumber: params.pageNumber,
      pageSize: params.pageSize,
    });
  }

  /** Hits the same report endpoint with `?format=csv` and triggers a browser download of the identical filtered data. */
  downloadCsv(path: string, params: QueryParams, fileNamePrefix: string): void {
    let httpParams = new HttpParams();

    for (const [key, value] of Object.entries({ ...params, format: 'csv' })) {
      if (value !== null && value !== undefined) {
        httpParams = httpParams.set(key, String(value));
      }
    }

    this.http.get(`${this.apiConfig.apiBaseUrl}${path}`, { params: httpParams, responseType: 'blob', withCredentials: true }).subscribe((blob) => {
      const url = URL.createObjectURL(blob);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = `${fileNamePrefix}-${new Date().toISOString().slice(0, 10)}.csv`;
      anchor.click();
      URL.revokeObjectURL(url);
    });
  }
}
