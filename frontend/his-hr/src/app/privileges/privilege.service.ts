import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ClinicalPrivilege, PrivilegeApproval, PrivilegeHistory, PrivilegeRequest } from './privilege.models';

export interface CreateClinicalPrivilegeRequest {
  code: string;
  name: string;
  description: string | null;
  specialty: string | null;
  requiredCredentialCategory: number | null;
}

export interface CreatePrivilegeRequestRequest {
  employeeId: string;
  clinicalPrivilegeId: string;
  privilegeType: number;
  justification: string;
  supportingEvidence: string | null;
}

@Injectable({ providedIn: 'root' })
export class PrivilegeService {
  private readonly apiClient = inject(ApiClient);

  listCatalog(includeInactive: boolean): Observable<ClinicalPrivilege[]> {
    return this.apiClient.get<ClinicalPrivilege[]>('/hr/clinical-privileges', { includeInactive });
  }

  createCatalogEntry(request: CreateClinicalPrivilegeRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/clinical-privileges', request, idempotencyKey);
  }

  setCatalogEntryActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/clinical-privileges/${id}/active`, { isActive });
  }

  listRequests(
    employeeId: string | null,
    status: string | null,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<PrivilegeRequest>> {
    return this.apiClient.get<OffsetPagedResponse<PrivilegeRequest>>('/hr/privilege-requests', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getRequestById(id: string): Observable<PrivilegeRequest> {
    return this.apiClient.get<PrivilegeRequest>(`/hr/privilege-requests/${id}`);
  }

  listApprovals(requestId: string): Observable<PrivilegeApproval[]> {
    return this.apiClient.get<PrivilegeApproval[]>(`/hr/privilege-requests/${requestId}/approvals`);
  }

  createRequest(request: CreatePrivilegeRequestRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/privilege-requests', request, idempotencyKey);
  }

  submitRequest(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/privilege-requests/${id}/submit`, {});
  }

  approveRequestStage(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/privilege-requests/${id}/approve`, { approverId, comments });
  }

  rejectRequest(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/privilege-requests/${id}/reject`, { approverId, comments });
  }

  withdrawRequest(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/privilege-requests/${id}/withdraw`, {});
  }

  listEmployeeGrants(employeeId: string): Observable<PrivilegeHistory[]> {
    return this.apiClient.get<PrivilegeHistory[]>('/hr/privilege-grants', { employeeId });
  }

  suspendGrant(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/privilege-grants/${id}/suspend`, {});
  }

  reinstateGrant(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/privilege-grants/${id}/reinstate`, {});
  }

  revokeGrant(id: string, revokedOn: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/privilege-grants/${id}/revoke`, { revokedOn });
  }
}
