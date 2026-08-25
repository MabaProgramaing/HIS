import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateWorkloadAssessmentRequest,
  RequiredStaffingForAssessment,
  UpdateWorkloadAssessmentRequest,
  WorkloadAssessment,
} from './workload-assessment.models';

@Injectable({ providedIn: 'root' })
export class WorkloadAssessmentService {
  private readonly apiClient = inject(ApiClient);

  list(
    orgUnitId: string | null,
    periodStart: string | null,
    periodEnd: string | null,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<WorkloadAssessment>> {
    return this.apiClient.get<OffsetPagedResponse<WorkloadAssessment>>('/hr/workload-assessments', {
      orgUnitId: orgUnitId ?? undefined,
      periodStart: periodStart ?? undefined,
      periodEnd: periodEnd ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<WorkloadAssessment> {
    return this.apiClient.get<WorkloadAssessment>(`/hr/workload-assessments/${id}`);
  }

  getRequiredStaffing(id: string): Observable<RequiredStaffingForAssessment> {
    return this.apiClient.get<RequiredStaffingForAssessment>(`/hr/workload-assessments/${id}/required-staffing`);
  }

  create(request: CreateWorkloadAssessmentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/workload-assessments', request, idempotencyKey);
  }

  update(request: UpdateWorkloadAssessmentRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/workload-assessments/${request.id}`, request);
  }
}
