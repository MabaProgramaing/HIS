import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CostCenter, CreateCostCenterRequest, UpdateCostCenterRequest } from './cost-center.models';

@Injectable({ providedIn: 'root' })
export class CostCenterService {
  private readonly apiClient = inject(ApiClient);

  list(
    facilityId: string | null,
    search: string | null,
    includeInactive: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<CostCenter>> {
    return this.apiClient.get<OffsetPagedResponse<CostCenter>>('/hr/cost-centers', {
      facilityId: facilityId ?? undefined,
      search: search ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<CostCenter> {
    return this.apiClient.get<CostCenter>(`/hr/cost-centers/${id}`);
  }

  create(request: CreateCostCenterRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/cost-centers', request, idempotencyKey);
  }

  update(request: UpdateCostCenterRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/cost-centers/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/cost-centers/${id}/active`, { isActive });
  }
}
