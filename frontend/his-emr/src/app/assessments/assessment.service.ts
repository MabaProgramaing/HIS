import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Assessment, CorrectAssessmentRequest, RecordAssessmentRequest } from './assessment.models';

@Injectable({ providedIn: 'root' })
export class AssessmentService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<Assessment>> {
    return this.apiClient.get<PaginatedResponse<Assessment>>(`/emr/assessments/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  record(request: RecordAssessmentRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/assessments', request, crypto.randomUUID());
  }

  /** Withdraws the assessment and records the corrected one in its place; returns the new assessment's id. */
  correct(id: string, request: CorrectAssessmentRequest): Observable<string> {
    return this.apiClient.post<string>(`/emr/assessments/${id}/corrections`, request, crypto.randomUUID());
  }

  markEnteredInError(id: string, reasonItemId: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/assessments/${id}/entered-in-error`, { reasonItemId });
  }
}
