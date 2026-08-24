import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Interview, ScheduleInterviewRequest, SubmitScorecardRequest } from './interview.models';

@Injectable({ providedIn: 'root' })
export class InterviewService {
  private readonly apiClient = inject(ApiClient);

  listByApplication(applicationId: string): Observable<Interview[]> {
    return this.apiClient.get<Interview[]>('/hr/interviews', { applicationId });
  }

  getById(id: string): Observable<Interview> {
    return this.apiClient.get<Interview>(`/hr/interviews/${id}`);
  }

  schedule(request: ScheduleInterviewRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/interviews', request, idempotencyKey);
  }

  reschedule(id: string, newScheduledAt: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/interviews/${id}/reschedule`, { newScheduledAt });
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/interviews/${id}/cancel`, {});
  }

  complete(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/interviews/${id}/complete`, {});
  }

  markNoShow(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/interviews/${id}/no-show`, {});
  }

  submitScorecard(request: SubmitScorecardRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/interviews/${request.interviewId}/scorecards`, request, idempotencyKey);
  }
}
