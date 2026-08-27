import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { DecideWorkflowStepRequest, DelegateWorkflowApprovalsRequest, PendingWorkflowApproval } from './my-approvals.models';

@Injectable({ providedIn: 'root' })
export class MyApprovalsService {
  private readonly apiClient = inject(ApiClient);

  listMyPendingApprovals(): Observable<PendingWorkflowApproval[]> {
    return this.apiClient.get<PendingWorkflowApproval[]>('/hr/workflows/my-pending-approvals');
  }

  decide(workflowInstanceId: string, request: DecideWorkflowStepRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/workflows/instances/${workflowInstanceId}/decide`, request);
  }

  delegate(request: DelegateWorkflowApprovalsRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/workflows/delegations', request, idempotencyKey);
  }
}
