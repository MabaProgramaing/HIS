import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client.service';
import type { OffsetPagedResponse } from '../models/offset-paged-response.model';
import type { RecordStatusFilter } from '../ui/data-table/data-table.models';
import type { CreateRoleRequest, PermissionSummary, RoleSummary, UpdateRoleRequest } from './admin.models';

@Injectable({ providedIn: 'root' })
export class RolesAdminService {
  private readonly apiClient = inject(ApiClient);

  list(
    pageNumber: number,
    pageSize: number,
    search?: string,
    deletedFilter?: RecordStatusFilter,
  ): Observable<OffsetPagedResponse<RoleSummary>> {
    return this.apiClient.get<OffsetPagedResponse<RoleSummary>>('/roles', { pageNumber, pageSize, search, deletedFilter });
  }

  getById(id: string): Observable<RoleSummary> {
    return this.apiClient.get<RoleSummary>(`/roles/${id}`);
  }

  create(request: CreateRoleRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/roles', request);
  }

  listPermissions(): Observable<readonly PermissionSummary[]> {
    return this.apiClient.get<readonly PermissionSummary[]>('/permissions');
  }

  update(id: string, request: UpdateRoleRequest): Observable<void> {
    return this.apiClient.put<void>(`/roles/${id}`, request);
  }

  delete(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/roles/${id}`);
  }
}
