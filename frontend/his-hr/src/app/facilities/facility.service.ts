import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateFacilityRequest, Facility, UpdateFacilityRequest } from './facility.models';

@Injectable({ providedIn: 'root' })
export class FacilityService {
  private readonly apiClient = inject(ApiClient);

  list(
    organizationId: string | null,
    search: string | null,
    includeInactive: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<Facility>> {
    return this.apiClient.get<OffsetPagedResponse<Facility>>('/hr/facilities', {
      organizationId: organizationId ?? undefined,
      search: search ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<Facility> {
    return this.apiClient.get<Facility>(`/hr/facilities/${id}`);
  }

  create(request: CreateFacilityRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/facilities', request, idempotencyKey);
  }

  update(request: UpdateFacilityRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/facilities/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/facilities/${id}/active`, { isActive });
  }
}
