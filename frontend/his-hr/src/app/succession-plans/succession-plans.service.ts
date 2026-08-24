import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddSuccessionCandidateRequest,
  CreateSuccessionPlanRequest,
  SuccessionCandidate,
  SuccessionPlan,
  UpdateSuccessionCandidateAssessmentRequest,
} from './succession-plans.models';

@Injectable({ providedIn: 'root' })
export class SuccessionPlanService {
  private readonly apiClient = inject(ApiClient);

  list(positionId: string | null, riskOfVacancy: number | null, isActive: boolean | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<SuccessionPlan>> {
    return this.apiClient.get<OffsetPagedResponse<SuccessionPlan>>('/hr/succession-plans', {
      positionId: positionId ?? undefined,
      riskOfVacancy: riskOfVacancy ?? undefined,
      isActive: isActive ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  listCandidates(
    planId: string | null,
    employeeId: string | null,
    readinessLevel: number | null,
    potentialRating: number | null,
    retentionRisk: number | null,
    pageNumber = 1,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<SuccessionCandidate>> {
    return this.apiClient.get<OffsetPagedResponse<SuccessionCandidate>>('/hr/succession-plans/candidates', {
      planId: planId ?? undefined,
      employeeId: employeeId ?? undefined,
      readinessLevel: readinessLevel ?? undefined,
      potentialRating: potentialRating ?? undefined,
      retentionRisk: retentionRisk ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<SuccessionPlan> {
    return this.apiClient.get<SuccessionPlan>(`/hr/succession-plans/${id}`);
  }

  create(request: CreateSuccessionPlanRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/succession-plans', request, idempotencyKey);
  }

  updateCurrentHolder(id: string, currentHolderEmployeeId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/succession-plans/${id}/current-holder`, { currentHolderEmployeeId });
  }

  updateRisk(id: string, riskOfVacancy: number, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/succession-plans/${id}/risk`, { riskOfVacancy, notes });
  }

  activate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/succession-plans/${id}/activate`, {});
  }

  deactivate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/succession-plans/${id}/deactivate`, {});
  }

  addCandidate(id: string, request: AddSuccessionCandidateRequest): Observable<string> {
    return this.apiClient.post<string>(`/hr/succession-plans/${id}/candidates`, request);
  }

  updateCandidateAssessment(candidateId: string, request: UpdateSuccessionCandidateAssessmentRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/succession-plans/candidates/${candidateId}`, request);
  }
}
