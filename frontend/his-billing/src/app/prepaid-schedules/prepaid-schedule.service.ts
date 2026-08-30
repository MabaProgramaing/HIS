import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePrepaidScheduleRequest, PrepaidSchedule, PrepaidScheduleSummary, RecognizeLineRequest } from './prepaid-schedule.models';

@Injectable({ providedIn: 'root' })
export class PrepaidScheduleService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<PrepaidScheduleSummary[]> {
    return this.apiClient.get<PrepaidScheduleSummary[]>('/billing/prepaid-schedules');
  }

  get(id: string): Observable<PrepaidSchedule> {
    return this.apiClient.get<PrepaidSchedule>(`/billing/prepaid-schedules/${id}`);
  }

  create(request: CreatePrepaidScheduleRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/prepaid-schedules', request, idempotencyKey);
  }

  recognizeLine(scheduleId: string, lineId: string, request: RecognizeLineRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/prepaid-schedules/${scheduleId}/lines/${lineId}/recognize`, request, idempotencyKey);
  }
}
