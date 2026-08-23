import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AddProblemRequest, Problem, ProblemChronicity, ProblemStatus } from './problem.models';

@Injectable({ providedIn: 'root' })
export class ProblemService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, status?: ProblemStatus, chronicity?: ProblemChronicity): Observable<Problem[]> {
    return this.apiClient.get<Problem[]>(`/emr/problems/patient/${patientId}`, { status, chronicity });
  }

  add(request: AddProblemRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/problems', request, crypto.randomUUID());
  }

  updateStatus(id: string, status: ProblemStatus, resolvedDate: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/problems/${id}/status`, { status, resolvedDate });
  }
}
