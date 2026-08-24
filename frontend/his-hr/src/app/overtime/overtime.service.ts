import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { OvertimeRequest } from './overtime.models';

export interface CreateOvertimeRequestRequest {
  employeeId: string;
  requestedByEmployeeId: string;
  type: number;
  overtimeDate: string;
  requestedHours: number;
  reason: string | null;
}

@Injectable({ providedIn: 'root' })
export class OvertimeService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: string | null): Observable<OvertimeRequest[]> {
    return this.apiClient.get<OvertimeRequest[]>('/hr/overtime', { employeeId: employeeId ?? undefined, status: status ?? undefined });
  }

  getById(id: string): Observable<OvertimeRequest> {
    return this.apiClient.get<OvertimeRequest>(`/hr/overtime/${id}`);
  }

  create(request: CreateOvertimeRequestRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/overtime', request, idempotencyKey);
  }

  approve(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/overtime/${id}/approve`, { approverId, comments });
  }

  reject(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/overtime/${id}/reject`, { approverId, comments });
  }

  validate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/overtime/${id}/validate`, {});
  }
}
