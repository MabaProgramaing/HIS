import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateDisciplinaryCaseRequest, DisciplinaryAction, DisciplinaryCase } from './disciplinary-cases.models';

@Injectable({ providedIn: 'root' })
export class DisciplinaryCaseService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: number | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<DisciplinaryCase>> {
    return this.apiClient.get<OffsetPagedResponse<DisciplinaryCase>>('/hr/disciplinary-cases', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<DisciplinaryCase> {
    return this.apiClient.get<DisciplinaryCase>(`/hr/disciplinary-cases/${id}`);
  }

  create(request: CreateDisciplinaryCaseRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/disciplinary-cases', request, idempotencyKey);
  }

  startInvestigation(id: string, investigatorId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/disciplinary-cases/${id}/start-investigation`, { investigatorId });
  }

  scheduleHearing(id: string, hearingDate: string, hearingNotes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/disciplinary-cases/${id}/schedule-hearing`, { hearingDate, hearingNotes });
  }

  recordDecision(id: string, decisionSummary: string, decisionDate: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/disciplinary-cases/${id}/record-decision`, { decisionSummary, decisionDate });
  }

  close(id: string, closureNotes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/disciplinary-cases/${id}/close`, { closureNotes });
  }

  listActions(id: string): Observable<DisciplinaryAction[]> {
    return this.apiClient.get<DisciplinaryAction[]>(`/hr/disciplinary-cases/${id}/actions`);
  }

  addAction(
    id: string,
    actionType: number,
    description: string,
    suspensionStartDate: string | null,
    suspensionEndDate: string | null,
  ): Observable<string> {
    return this.apiClient.post<string>(`/hr/disciplinary-cases/${id}/actions`, { actionType, description, suspensionStartDate, suspensionEndDate });
  }

  /** HR sign-off. Sends no approver (HIS-179): the server records the signed-in user. */
  approveAction(actionId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/disciplinary-cases/actions/${actionId}/approve`, {});
  }

  rejectAction(actionId: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/disciplinary-cases/actions/${actionId}/reject`, { reason });
  }

  issueAction(actionId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/disciplinary-cases/actions/${actionId}/issue`, {});
  }

  appealAction(actionId: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/disciplinary-cases/actions/${actionId}/appeal`, { reason });
  }

  resolveAppeal(actionId: string, outcome: number, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/disciplinary-cases/actions/${actionId}/resolve-appeal`, { outcome, notes });
  }
}
