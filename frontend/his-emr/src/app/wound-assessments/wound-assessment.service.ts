import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { RecordWoundAssessmentRequest, WoundAssessment } from './wound-assessment.models';

@Injectable({ providedIn: 'root' })
export class WoundAssessmentService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<WoundAssessment>> {
    return this.apiClient.get<PaginatedResponse<WoundAssessment>>(`/emr/wound-assessments/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  record(request: RecordWoundAssessmentRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/wound-assessments', request, crypto.randomUUID());
  }
}
