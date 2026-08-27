import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateWorkAuthorizationRequest, RenewWorkAuthorizationRequest, WorkAuthorization } from './work-authorization.models';

@Injectable({ providedIn: 'root' })
export class WorkAuthorizationService {
  private readonly apiClient = inject(ApiClient);

  list(
    employeeId: string | null,
    status: string | null,
    currentVersionOnly: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<WorkAuthorization>> {
    return this.apiClient.get<OffsetPagedResponse<WorkAuthorization>>('/hr/work-authorizations', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      currentVersionOnly,
      pageNumber,
      pageSize,
    });
  }

  expiring(daysAhead: number, pageNumber = 1, pageSize = 20): Observable<OffsetPagedResponse<WorkAuthorization>> {
    return this.apiClient.get<OffsetPagedResponse<WorkAuthorization>>('/hr/work-authorizations/expiring', { daysAhead, pageNumber, pageSize });
  }

  getById(id: string): Observable<WorkAuthorization> {
    return this.apiClient.get<WorkAuthorization>(`/hr/work-authorizations/${id}`);
  }

  create(request: CreateWorkAuthorizationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/work-authorizations', request, idempotencyKey);
  }

  renew(request: RenewWorkAuthorizationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/work-authorizations/${request.workAuthorizationId}/renew`, request, idempotencyKey);
  }

  revoke(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/work-authorizations/${id}/revoke`, {});
  }
}
