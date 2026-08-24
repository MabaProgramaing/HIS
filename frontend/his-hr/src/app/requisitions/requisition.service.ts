import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateRequisitionRequest, Requisition, RequisitionApproval, UpdateRequisitionRequest } from './requisition.models';

@Injectable({ providedIn: 'root' })
export class RequisitionService {
  private readonly apiClient = inject(ApiClient);

  list(
    status: string | null,
    hiringManagerId: string | null,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<Requisition>> {
    return this.apiClient.get<OffsetPagedResponse<Requisition>>('/hr/requisitions', {
      status: status ?? undefined,
      hiringManagerId: hiringManagerId ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<Requisition> {
    return this.apiClient.get<Requisition>(`/hr/requisitions/${id}`);
  }

  approvals(id: string): Observable<RequisitionApproval[]> {
    return this.apiClient.get<RequisitionApproval[]>(`/hr/requisitions/${id}/approvals`);
  }

  create(request: CreateRequisitionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/requisitions', request, idempotencyKey);
  }

  update(request: UpdateRequisitionRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/requisitions/${request.id}`, request);
  }

  submit(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/requisitions/${id}/submit`, {});
  }

  approve(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/requisitions/${id}/approve`, { approverId, comments });
  }

  reject(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/requisitions/${id}/reject`, { approverId, comments });
  }

  publish(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/requisitions/${id}/publish`, {});
  }

  hold(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/requisitions/${id}/hold`, {});
  }

  resume(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/requisitions/${id}/resume`, {});
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/requisitions/${id}/cancel`, {});
  }
}
