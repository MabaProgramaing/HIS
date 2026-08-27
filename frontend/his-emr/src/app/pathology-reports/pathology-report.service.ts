import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PathologyReport, PathologyReportSummary, RecordPathologyReportRequest } from './pathology-report.models';

@Injectable({ providedIn: 'root' })
export class PathologyReportService {
  private readonly apiClient = inject(ApiClient);

  getById(id: string): Observable<PathologyReport> {
    return this.apiClient.get<PathologyReport>(`/emr/pathology-reports/${id}`);
  }

  listForPatient(patientId: string): Observable<PathologyReportSummary[]> {
    return this.apiClient.get<PathologyReportSummary[]>(`/emr/pathology-reports/patient/${patientId}`);
  }

  record(request: RecordPathologyReportRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/pathology-reports', request, crypto.randomUUID());
  }

  finalize(id: string, diagnosis: string, finalInterpretation: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/pathology-reports/${id}/finalize`, { diagnosis, finalInterpretation });
  }

  amend(id: string, amendedText: string, reason: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/emr/pathology-reports/${id}/amendments`, { amendedText, reason }, crypto.randomUUID());
  }
}
