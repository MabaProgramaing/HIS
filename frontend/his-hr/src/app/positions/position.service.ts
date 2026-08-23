import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePositionRequest, Position, UpdatePositionRequest } from './position.models';

@Injectable({ providedIn: 'root' })
export class PositionService {
  private readonly apiClient = inject(ApiClient);

  list(
    facilityId: string | null,
    orgUnitId: string | null,
    status: string | null,
    search: string | null,
    includeInactive: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<Position>> {
    return this.apiClient.get<OffsetPagedResponse<Position>>('/hr/positions', {
      facilityId: facilityId ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
      status: status ?? undefined,
      search: search ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<Position> {
    return this.apiClient.get<Position>(`/hr/positions/${id}`);
  }

  create(request: CreatePositionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/positions', request, idempotencyKey);
  }

  update(request: UpdatePositionRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/positions/${request.id}`, request);
  }

  freeze(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/positions/${id}/freeze`, {});
  }

  unfreeze(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/positions/${id}/unfreeze`, {});
  }

  abolish(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/positions/${id}/abolish`, {});
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/positions/${id}/active`, { isActive });
  }
}
