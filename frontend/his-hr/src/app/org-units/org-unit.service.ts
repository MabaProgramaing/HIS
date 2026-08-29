import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateOrgUnitRequest, OrgUnit, UpdateOrgUnitRequest } from './org-unit.models';

@Injectable({ providedIn: 'root' })
export class OrgUnitService {
  private readonly apiClient = inject(ApiClient);

  list(
    facilityId: string,
    search: string | null,
    includeInactive: boolean,
    pageNumber: number,
    pageSize = 50,
  ): Observable<OffsetPagedResponse<OrgUnit>> {
    return this.apiClient.get<OffsetPagedResponse<OrgUnit>>('/hr/org-units', {
      facilityId,
      search: search ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<OrgUnit> {
    return this.apiClient.get<OrgUnit>(`/hr/org-units/${id}`);
  }

  create(request: CreateOrgUnitRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/org-units', request, idempotencyKey);
  }

  update(request: UpdateOrgUnitRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/org-units/${request.id}`, request);
  }

  move(id: string, newParentId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/org-units/${id}/parent`, { newParentId });
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/org-units/${id}/active`, { isActive });
  }

  setHead(id: string, employeeId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/org-units/${id}/head`, { employeeId });
  }
}
