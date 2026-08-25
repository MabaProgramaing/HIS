import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ReportSafetyIncidentRequest, SafetyIncident } from './safety-incidents.models';

@Injectable({ providedIn: 'root' })
export class SafetyIncidentService {
  private readonly apiClient = inject(ApiClient);

  list(
    facilityId: string | null,
    status: number | null,
    incidentType: number | null,
    pageNumber = 1,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<SafetyIncident>> {
    return this.apiClient.get<OffsetPagedResponse<SafetyIncident>>('/hr/safety-incidents', {
      facilityId: facilityId ?? undefined,
      status: status ?? undefined,
      incidentType: incidentType ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<SafetyIncident> {
    return this.apiClient.get<SafetyIncident>(`/hr/safety-incidents/${id}`);
  }

  report(request: ReportSafetyIncidentRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/safety-incidents', request, idempotencyKey);
  }

  startInvestigation(id: string, investigatorId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/safety-incidents/${id}/start-investigation`, { investigatorId });
  }

  recordActions(id: string, rootCause: string, correctiveActions: string, preventiveActions: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/safety-incidents/${id}/record-actions`, { rootCause, correctiveActions, preventiveActions });
  }

  recordReturnToWork(id: string, returnToWorkDate: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/safety-incidents/${id}/return-to-work`, { returnToWorkDate });
  }

  close(id: string, closureNotes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/safety-incidents/${id}/close`, { closureNotes });
  }
}
