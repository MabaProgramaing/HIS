import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateOrganizationRequest, Organization, UpdateOrganizationRequest } from './organization.models';

@Injectable({ providedIn: 'root' })
export class OrganizationService {
  private readonly apiClient = inject(ApiClient);

  list(search: string | null, includeInactive: boolean, pageNumber: number, pageSize = 20): Observable<OffsetPagedResponse<Organization>> {
    return this.apiClient.get<OffsetPagedResponse<Organization>>('/hr/organizations', {
      search: search ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<Organization> {
    return this.apiClient.get<Organization>(`/hr/organizations/${id}`);
  }

  create(request: CreateOrganizationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/organizations', request, idempotencyKey);
  }

  update(request: UpdateOrganizationRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/organizations/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/organizations/${id}/active`, { isActive });
  }
}
