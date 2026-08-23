import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateWorkforceEstablishmentRequest,
  UpdateWorkforceEstablishmentRequest,
  WorkforceEstablishment,
} from './workforce-establishment.models';

@Injectable({ providedIn: 'root' })
export class WorkforceEstablishmentService {
  private readonly apiClient = inject(ApiClient);

  list(
    facilityId: string | null,
    orgUnitId: string | null,
    includeInactive: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<WorkforceEstablishment>> {
    return this.apiClient.get<OffsetPagedResponse<WorkforceEstablishment>>('/hr/workforce-establishments', {
      facilityId: facilityId ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<WorkforceEstablishment> {
    return this.apiClient.get<WorkforceEstablishment>(`/hr/workforce-establishments/${id}`);
  }

  create(request: CreateWorkforceEstablishmentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/workforce-establishments', request, idempotencyKey);
  }

  update(request: UpdateWorkforceEstablishmentRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/workforce-establishments/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/workforce-establishments/${id}/active`, { isActive });
  }
}
