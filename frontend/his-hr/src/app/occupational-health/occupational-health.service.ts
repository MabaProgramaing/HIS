import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { OccupationalHealthAssessment, ScheduleOccupationalHealthAssessmentRequest } from './occupational-health.models';

@Injectable({ providedIn: 'root' })
export class OccupationalHealthService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<OccupationalHealthAssessment>> {
    return this.apiClient.get<OffsetPagedResponse<OccupationalHealthAssessment>>('/hr/occupational-health', {
      employeeId: employeeId ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  listDue(daysAhead: number, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<OccupationalHealthAssessment>> {
    return this.apiClient.get<OffsetPagedResponse<OccupationalHealthAssessment>>('/hr/occupational-health/due', {
      daysAhead,
      pageNumber,
      pageSize,
    });
  }

  schedule(request: ScheduleOccupationalHealthAssessmentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/occupational-health', request, idempotencyKey);
  }

  complete(
    id: string,
    fitnessStatus: number,
    conductedBy: string,
    restrictionDetails: string | null,
    restrictionStartDate: string | null,
    restrictionEndDate: string | null,
    nextAssessmentDueDate: string | null,
  ): Observable<void> {
    return this.apiClient.put<void>(`/hr/occupational-health/${id}/complete`, {
      fitnessStatus,
      conductedBy,
      restrictionDetails,
      restrictionStartDate,
      restrictionEndDate,
      nextAssessmentDueDate,
    });
  }

  cancel(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/occupational-health/${id}/cancel`, { reason });
  }
}
