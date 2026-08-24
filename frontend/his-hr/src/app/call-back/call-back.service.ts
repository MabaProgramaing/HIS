import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CallBackEvent } from './call-back.models';

export interface CreateCallBackEventRequest {
  employeeId: string;
  callTime: string;
  calledByEmployeeId: string;
  reason: string;
}

@Injectable({ providedIn: 'root' })
export class CallBackService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: string | null): Observable<CallBackEvent[]> {
    return this.apiClient.get<CallBackEvent[]>('/hr/call-back', { employeeId: employeeId ?? undefined, status: status ?? undefined });
  }

  getById(id: string): Observable<CallBackEvent> {
    return this.apiClient.get<CallBackEvent>(`/hr/call-back/${id}`);
  }

  create(request: CreateCallBackEventRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/call-back', request, idempotencyKey);
  }

  recordAttendance(id: string, arrivalAt: string, departureAt: string, workedHours: number, compensation: number | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/call-back/${id}/attendance`, { arrivalAt, departureAt, workedHours, compensation });
  }

  approve(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/call-back/${id}/approve`, {});
  }

  reject(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/call-back/${id}/reject`, {});
  }
}
