import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Assessment, RecordAssessmentRequest, UpdateAssessmentRequest } from './assessment.models';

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

  update(request: UpdateAssessmentRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/assessments/${request.id}`, request);
  }
}
