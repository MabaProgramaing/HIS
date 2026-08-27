import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateStaffingStandardRequest,
  StaffingStandard,
  UpdateStaffingStandardRequest,
} from './staffing-standard.models';

@Injectable({ providedIn: 'root' })
export class StaffingStandardService {
  private readonly apiClient = inject(ApiClient);

  list(
    orgUnitId: string | null,
    jobId: string | null,
    metricType: number | null,
    includeInactive: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<StaffingStandard>> {
    return this.apiClient.get<OffsetPagedResponse<StaffingStandard>>('/hr/staffing-standards', {
      orgUnitId: orgUnitId ?? undefined,
      jobId: jobId ?? undefined,
      metricType: metricType ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<StaffingStandard> {
    return this.apiClient.get<StaffingStandard>(`/hr/staffing-standards/${id}`);
  }

  create(request: CreateStaffingStandardRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/staffing-standards', request, idempotencyKey);
  }

  update(request: UpdateStaffingStandardRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/staffing-standards/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/staffing-standards/${id}/active`, { isActive });
  }
}
