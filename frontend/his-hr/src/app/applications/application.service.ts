import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ApplicationComparisonRow,
  ApplicationDetail,
  CandidateMatch,
  HireCandidateRequest,
  JobApplication,
  RecruitmentAnalytics,
} from './application.models';

@Injectable({ providedIn: 'root' })
export class ApplicationService {
  private readonly apiClient = inject(ApiClient);

  list(
    requisitionId: string | null,
    candidateId: string | null,
    stage: number | null,
    isActive: boolean | null,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<JobApplication>> {
    return this.apiClient.get<OffsetPagedResponse<JobApplication>>('/hr/applications', {
      requisitionId: requisitionId ?? undefined,
      candidateId: candidateId ?? undefined,
      stage: stage ?? undefined,
      isActive: isActive ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<ApplicationDetail> {
    return this.apiClient.get<ApplicationDetail>(`/hr/applications/${id}`);
  }

  generateCandidateMatch(id: string): Observable<CandidateMatch> {
    return this.apiClient.get<CandidateMatch>(`/hr/applications/${id}/candidate-match`);
  }

  comparison(requisitionId: string): Observable<ApplicationComparisonRow[]> {
    return this.apiClient.get<ApplicationComparisonRow[]>('/hr/applications/comparison', { requisitionId });
  }

  analytics(): Observable<RecruitmentAnalytics> {
    return this.apiClient.get<RecruitmentAnalytics>('/hr/applications/analytics');
  }

  create(candidateId: string, requisitionId: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/applications', { candidateId, requisitionId }, idempotencyKey);
  }

  moveStage(id: string, stage: number, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/applications/${id}/stage`, { stage, notes });
  }

  reject(id: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/applications/${id}/reject`, { reason });
  }

  hire(request: HireCandidateRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/applications/${request.applicationId}/hire`, request, idempotencyKey);
  }
}
