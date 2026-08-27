import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateJobDescriptionRequest, JobDescription, JobDescriptionAcknowledgement, JobDescriptionDraft } from './job-description.models';

@Injectable({ providedIn: 'root' })
export class JobDescriptionService {
  private readonly apiClient = inject(ApiClient);

  listByJob(jobId: string): Observable<JobDescription[]> {
    return this.apiClient.get<JobDescription[]>('/hr/job-descriptions', { jobId });
  }

  generateDraft(jobId: string, additionalContext: string | null): Observable<JobDescriptionDraft> {
    return this.apiClient.post<JobDescriptionDraft>('/hr/job-descriptions/draft', { jobId, additionalContext });
  }

  getById(id: string): Observable<JobDescription> {
    return this.apiClient.get<JobDescription>(`/hr/job-descriptions/${id}`);
  }

  listAcknowledgements(jobDescriptionId: string): Observable<JobDescriptionAcknowledgement[]> {
    return this.apiClient.get<JobDescriptionAcknowledgement[]>(`/hr/job-descriptions/${jobDescriptionId}/acknowledgements`);
  }

  create(request: CreateJobDescriptionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/job-descriptions', request, idempotencyKey);
  }

  activate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/job-descriptions/${id}/activate`, {});
  }

  acknowledge(jobDescriptionId: string, employeeId: string, signedBy: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/job-descriptions/${jobDescriptionId}/acknowledge`, { employeeId, signedBy }, idempotencyKey);
  }
}
