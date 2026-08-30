import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ApiClient, ApiConfigService, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  Candidate,
  CandidateDetail,
  CreateCandidateRequest,
  DuplicateCandidate,
  UpdateCandidateRequest,
} from './candidate.models';

export interface AddCandidateEducationRequest {
  institution: string;
  degree: string;
  fieldOfStudy: string | null;
  startYear: number | null;
  endYear: number | null;
  gradeOrGpa: string | null;
}

export interface AddCandidateEmploymentHistoryRequest {
  employerName: string;
  jobTitle: string;
  startDate: string;
  endDate: string | null;
  isCurrent: boolean;
  responsibilities: string | null;
}

export interface CandidateCvExtraction {
  skillsSummary: string | null;
  licensesSummary: string | null;
  certificationsSummary: string | null;
}

@Injectable({ providedIn: 'root' })
export class CandidateService {
  private readonly apiClient = inject(ApiClient);
  private readonly http = inject(HttpClient);
  private readonly apiConfig = inject(ApiConfigService);

  list(
    search: string | null,
    isActive: boolean | null,
    isBlacklisted: boolean | null,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<Candidate>> {
    return this.apiClient.get<OffsetPagedResponse<Candidate>>('/hr/candidates', {
      search: search ?? undefined,
      isActive: isActive ?? undefined,
      isBlacklisted: isBlacklisted ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<CandidateDetail> {
    return this.apiClient.get<CandidateDetail>(`/hr/candidates/${id}`);
  }

  findDuplicates(id: string): Observable<DuplicateCandidate[]> {
    return this.apiClient.get<DuplicateCandidate[]>(`/hr/candidates/${id}/duplicate-candidates`);
  }

  create(request: CreateCandidateRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/candidates', request, idempotencyKey);
  }

  update(request: UpdateCandidateRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/candidates/${request.id}`, request);
  }

  setBlacklisted(id: string, blacklisted: boolean, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/candidates/${id}/blacklist`, { blacklisted, reason });
  }

  addEducation(candidateId: string, request: AddCandidateEducationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/candidates/${candidateId}/education`, { candidateId, ...request }, idempotencyKey);
  }

  addEmploymentHistory(
    candidateId: string,
    request: AddCandidateEmploymentHistoryRequest,
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(
      `/hr/candidates/${candidateId}/employment-history`,
      { candidateId, ...request },
      idempotencyKey,
    );
  }

  uploadDocument(candidateId: string, documentType: number, file: File): Observable<{ id: string }> {
    const formData = new FormData();
    formData.set('documentType', String(documentType));
    formData.set('file', file, file.name);

    return this.apiClient.post<{ id: string }>(`/hr/candidates/${candidateId}/documents`, formData);
  }

  deleteDocument(documentId: string): Observable<void> {
    return this.apiClient.delete<void>(`/hr/candidates/documents/${documentId}`);
  }

  generateCvExtraction(candidateId: string): Observable<CandidateCvExtraction> {
    return this.apiClient.get<CandidateCvExtraction>(`/hr/candidates/${candidateId}/cv-extraction`);
  }

  downloadDocument(documentId: string, fileName: string): void {
    this.http
      .get(`${this.apiConfig.apiBaseUrl}/hr/candidates/documents/${documentId}/download`, { responseType: 'blob', withCredentials: true })
      .subscribe((blob) => {
        const url = URL.createObjectURL(blob);
        const anchor = document.createElement('a');
        anchor.href = url;
        anchor.download = fileName;
        anchor.click();
        URL.revokeObjectURL(url);
      });
  }
}
