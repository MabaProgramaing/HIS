import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CompensationChangeRequest, CompensationChangeRequestApproval, CreateCompensationChangeRequestRequest } from './compensation-requests.models';

@Injectable({ providedIn: 'root' })
export class CompensationRequestService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: string | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<CompensationChangeRequest>> {
    return this.apiClient.get<OffsetPagedResponse<CompensationChangeRequest>>('/hr/compensation-change-requests', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<CompensationChangeRequest> {
    return this.apiClient.get<CompensationChangeRequest>(`/hr/compensation-change-requests/${id}`);
  }

  listApprovals(id: string): Observable<CompensationChangeRequestApproval[]> {
    return this.apiClient.get<CompensationChangeRequestApproval[]>(`/hr/compensation-change-requests/${id}/approvals`);
  }

  create(request: CreateCompensationChangeRequestRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/compensation-change-requests', request, idempotencyKey);
  }

  submit(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/compensation-change-requests/${id}/submit`, {});
  }

  approve(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/compensation-change-requests/${id}/approve`, { approverId, comments });
  }

  reject(id: string, approverId: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/compensation-change-requests/${id}/reject`, { approverId, reason });
  }

  cancel(id: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/compensation-change-requests/${id}/cancel`, { reason });
  }
}
