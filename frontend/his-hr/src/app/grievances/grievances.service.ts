import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateGrievanceRequest, Grievance, GrievanceInvestigationNote } from './grievances.models';

@Injectable({ providedIn: 'root' })
export class GrievanceService {
  private readonly apiClient = inject(ApiClient);

  list(
    employeeId: string | null,
    status: number | null,
    category: number | null,
    pageNumber = 1,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<Grievance>> {
    return this.apiClient.get<OffsetPagedResponse<Grievance>>('/hr/grievances', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      category: category ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<Grievance> {
    return this.apiClient.get<Grievance>(`/hr/grievances/${id}`);
  }

  create(request: CreateGrievanceRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/grievances', request, idempotencyKey);
  }

  assignInvestigator(id: string, investigatorId: string, slaDueDate: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/grievances/${id}/assign-investigator`, { investigatorId, slaDueDate });
  }

  escalate(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/grievances/${id}/escalate`, { reason });
  }

  resolve(id: string, outcome: string, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/grievances/${id}/resolve`, { outcome, notes });
  }

  dismiss(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/grievances/${id}/dismiss`, { reason });
  }

  appeal(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/grievances/${id}/appeal`, { reason });
  }

  resolveAppeal(id: string, outcome: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/grievances/${id}/appeal/resolve`, { outcome });
  }

  listInvestigationNotes(id: string): Observable<GrievanceInvestigationNote[]> {
    return this.apiClient.get<GrievanceInvestigationNote[]>(`/hr/grievances/${id}/investigation-notes`);
  }

  addInvestigationNote(id: string, note: string, recordedBy: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/grievances/${id}/investigation-notes`, { note, recordedBy });
  }
}
