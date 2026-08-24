import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateJobRequest, Job, SaveJobRequest } from './job.models';

@Injectable({ providedIn: 'root' })
export class JobService {
  private readonly apiClient = inject(ApiClient);

  list(
    jobFamilyId: string | null,
    search: string | null,
    includeInactive: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<Job>> {
    return this.apiClient.get<OffsetPagedResponse<Job>>('/hr/jobs', {
      jobFamilyId: jobFamilyId ?? undefined,
      search: search ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<Job> {
    return this.apiClient.get<Job>(`/hr/jobs/${id}`);
  }

  create(request: CreateJobRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/jobs', request, idempotencyKey);
  }

  update(id: string, request: SaveJobRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/jobs/${id}`, { id, ...request });
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/jobs/${id}/active`, { isActive });
  }
}
