import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AttendanceAdjustmentApproval, AttendanceAdjustmentRequest } from './attendance-adjustment.models';

export interface CreateAttendanceAdjustmentRequest {
  employeeId: string;
  attendanceDate: string;
  adjustmentType: number;
  requestedCheckInAt: string | null;
  requestedCheckOutAt: string | null;
  reason: string;
}

@Injectable({ providedIn: 'root' })
export class AttendanceAdjustmentService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: string | null, pageNumber: number, pageSize = 20): Observable<OffsetPagedResponse<AttendanceAdjustmentRequest>> {
    return this.apiClient.get<OffsetPagedResponse<AttendanceAdjustmentRequest>>('/hr/attendance-adjustments', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<AttendanceAdjustmentRequest> {
    return this.apiClient.get<AttendanceAdjustmentRequest>(`/hr/attendance-adjustments/${id}`);
  }

  listApprovals(id: string): Observable<AttendanceAdjustmentApproval[]> {
    return this.apiClient.get<AttendanceAdjustmentApproval[]>(`/hr/attendance-adjustments/${id}/approvals`);
  }

  create(request: CreateAttendanceAdjustmentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/attendance-adjustments', request, idempotencyKey);
  }

  approve(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/attendance-adjustments/${id}/approve`, { approverId, comments });
  }

  reject(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/attendance-adjustments/${id}/reject`, { approverId, comments });
  }
}
