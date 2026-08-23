import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { JobFamily, JobGrade } from './job-master-data.models';

@Injectable({ providedIn: 'root' })
export class JobMasterDataService {
  private readonly apiClient = inject(ApiClient);

  listJobFamilies(includeInactive = false): Observable<JobFamily[]> {
    return this.apiClient.get<JobFamily[]>('/hr/job-families', { includeInactive });
  }

  createJobFamily(request: { code: string; name: string; arabicName: string | null }, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/job-families', request, idempotencyKey);
  }

  setJobFamilyActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/job-families/${id}/active`, { isActive });
  }

  listJobGrades(includeInactive = false): Observable<JobGrade[]> {
    return this.apiClient.get<JobGrade[]>('/hr/job-grades', { includeInactive });
  }

  createJobGrade(
    request: { code: string; name: string; level: number; arabicName: string | null },
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/job-grades', request, idempotencyKey);
  }

  setJobGradeActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/job-grades/${id}/active`, { isActive });
  }
}
