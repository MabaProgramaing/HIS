import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateLeaveRequestRequest, LeaveRequest, LeaveRequestApproval } from './leave-requests.models';

@Injectable({ providedIn: 'root' })
export class LeaveRequestService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: string | null, pageNumber: number, pageSize = 20): Observable<OffsetPagedResponse<LeaveRequest>> {
    return this.apiClient.get<OffsetPagedResponse<LeaveRequest>>('/hr/leave-requests', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<LeaveRequest> {
    return this.apiClient.get<LeaveRequest>(`/hr/leave-requests/${id}`);
  }

  listApprovals(id: string): Observable<LeaveRequestApproval[]> {
    return this.apiClient.get<LeaveRequestApproval[]>(`/hr/leave-requests/${id}/approvals`);
  }

  create(request: CreateLeaveRequestRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/leave-requests', request, idempotencyKey);
  }

  approve(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/leave-requests/${id}/approve`, { approverId, comments });
  }

  reject(id: string, approverId: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/leave-requests/${id}/reject`, { approverId, reason });
  }

  cancel(id: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/leave-requests/${id}/cancel`, { reason });
  }
}
