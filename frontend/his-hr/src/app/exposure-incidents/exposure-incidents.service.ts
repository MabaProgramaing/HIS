import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ExposureFollowUpTest, ExposureIncident, ReportExposureIncidentRequest } from './exposure-incidents.models';

@Injectable({ providedIn: 'root' })
export class ExposureIncidentService {
  private readonly apiClient = inject(ApiClient);

  list(
    employeeId: string | null,
    status: number | null,
    exposureType: number | null,
    pageNumber = 1,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<ExposureIncident>> {
    return this.apiClient.get<OffsetPagedResponse<ExposureIncident>>('/hr/exposure-incidents', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      exposureType: exposureType ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<ExposureIncident> {
    return this.apiClient.get<ExposureIncident>(`/hr/exposure-incidents/${id}`);
  }

  report(request: ReportExposureIncidentRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/exposure-incidents', request, idempotencyKey);
  }

  assess(id: string, assessmentNotes: string | null, prophylaxisGiven: boolean, prophylaxisDetails: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/exposure-incidents/${id}/assess`, { assessmentNotes, prophylaxisGiven, prophylaxisDetails });
  }

  applyWorkRestriction(id: string, details: string, startDate: string, endDate: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/exposure-incidents/${id}/work-restriction`, { details, startDate, endDate });
  }

  liftWorkRestriction(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/exposure-incidents/${id}/work-restriction/lift`, {});
  }

  clear(id: string, clearedBy: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/exposure-incidents/${id}/clear`, { clearedBy });
  }

  close(id: string, closureNotes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/exposure-incidents/${id}/close`, { closureNotes });
  }

  listFollowUpTests(id: string): Observable<ExposureFollowUpTest[]> {
    return this.apiClient.get<ExposureFollowUpTest[]>(`/hr/exposure-incidents/${id}/follow-up-tests`);
  }

  addFollowUpTest(id: string, testType: string, testDate: string, notes: string | null): Observable<string> {
    return this.apiClient.post<string>(`/hr/exposure-incidents/${id}/follow-up-tests`, { testType, testDate, notes });
  }

  recordFollowUpTestResult(testId: string, result: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/exposure-incidents/follow-up-tests/${testId}/result`, { result });
  }
}
