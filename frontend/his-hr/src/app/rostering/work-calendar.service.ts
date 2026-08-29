import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateWorkCalendarRequest, ReviseWorkCalendarRequest, WorkCalendar } from './work-calendar.models';

@Injectable({ providedIn: 'root' })
export class WorkCalendarService {
  private readonly apiClient = inject(ApiClient);

  list(facilityId: string | null, includeInactive: boolean): Observable<WorkCalendar[]> {
    return this.apiClient.get<WorkCalendar[]>('/hr/work-calendars', {
      facilityId: facilityId ?? undefined,
      includeInactive,
    });
  }

  create(request: CreateWorkCalendarRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/work-calendars', request, idempotencyKey);
  }

  revise(request: ReviseWorkCalendarRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/work-calendars/${request.previousCalendarId}/revise`, request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/work-calendars/${id}/active`, { isActive });
  }
}
