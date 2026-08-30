import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AttendancePeriod, AttendancePeriodException, CloseAttendancePeriodResult } from './attendance-period.models';

@Injectable({ providedIn: 'root' })
export class AttendancePeriodService {
  private readonly apiClient = inject(ApiClient);

  list(facilityId: string | null, status: string | null): Observable<AttendancePeriod[]> {
    return this.apiClient.get<AttendancePeriod[]>('/hr/attendance-periods', { facilityId: facilityId ?? undefined, status: status ?? undefined });
  }

  getById(id: string): Observable<AttendancePeriod> {
    return this.apiClient.get<AttendancePeriod>(`/hr/attendance-periods/${id}`);
  }

  create(facilityId: string, periodStart: string, periodEnd: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/attendance-periods', { facilityId, periodStart, periodEnd }, idempotencyKey);
  }

  submitForReview(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/attendance-periods/${id}/submit-for-review`, {});
  }

  close(id: string): Observable<CloseAttendancePeriodResult> {
    return this.apiClient.put<CloseAttendancePeriodResult>(`/hr/attendance-periods/${id}/close`, {});
  }

  markExported(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/attendance-periods/${id}/mark-exported`, {});
  }

  listExceptions(id: string): Observable<AttendancePeriodException[]> {
    return this.apiClient.get<AttendancePeriodException[]>(`/hr/attendance-periods/${id}/exceptions`);
  }
}
