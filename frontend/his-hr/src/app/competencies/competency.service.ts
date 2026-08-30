import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Competency, CompetencyAssessment, EmployeeCompetency, PositionCompetency } from './competency.models';

export interface RecordCompetencyAssessmentRequest {
  employeeId: string;
  competencyId: string;
  assessorId: string;
  assessmentDate: string;
  assessmentMethod: string | null;
  score: number | null;
  result: number;
  level: number;
  evidence: string | null;
  expiryDate: string | null;
  reassessmentDate: string | null;
}

@Injectable({ providedIn: 'root' })
export class CompetencyService {
  private readonly apiClient = inject(ApiClient);

  listCatalog(includeInactive: boolean): Observable<Competency[]> {
    return this.apiClient.get<Competency[]>('/hr/competencies', { includeInactive });
  }

  createCatalogEntry(code: string, name: string, description: string | null, type: number, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/competencies', { code, name, description, type }, idempotencyKey);
  }

  setCatalogEntryActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/competencies/${id}/active`, { isActive });
  }

  listPositionCompetencies(positionId: string): Observable<PositionCompetency[]> {
    return this.apiClient.get<PositionCompetency[]>(`/hr/competencies/positions/${positionId}`);
  }

  linkToPosition(
    positionId: string,
    competencyId: string,
    isMandatory: boolean,
    requiredLevel: number,
    idempotencyKey: string,
  ): Observable<string> {
    return this.apiClient.post<string>('/hr/competencies/positions', { positionId, competencyId, isMandatory, requiredLevel }, idempotencyKey);
  }

  unlinkFromPosition(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/hr/competencies/positions/${id}`);
  }

  getEmployeeCompetencies(employeeId: string): Observable<EmployeeCompetency[]> {
    return this.apiClient.get<EmployeeCompetency[]>(`/hr/competencies/employees/${employeeId}`);
  }

  listAssessments(employeeId: string, competencyId: string | null = null): Observable<CompetencyAssessment[]> {
    return this.apiClient.get<CompetencyAssessment[]>(`/hr/competencies/employees/${employeeId}/assessments`, {
      competencyId: competencyId ?? undefined,
    });
  }

  recordAssessment(request: RecordCompetencyAssessmentRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/competencies/assessments', request, idempotencyKey);
  }
}
