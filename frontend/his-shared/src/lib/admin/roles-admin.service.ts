import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client.service';
import type { OffsetPagedResponse } from '../models/offset-paged-response.model';
import type { RecordStatusFilter } from '../ui/data-table/data-table.models';
import type { CreateRoleRequest, PermissionSummary, RoleSummary, UpdateRoleRequest } from './admin.models';

/** The per-column filters the Roles list's filterable columns (Name/Description) narrow on, ANDed on top of `search`. */
export interface RoleColumnFilters {
  nameFilter?: string;
  descriptionFilter?: string;
}

@Injectable({ providedIn: 'root' })
export class RolesAdminService {
  private readonly apiClient = inject(ApiClient);

  list(
    pageNumber: number,
    pageSize: number,
    search?: string,
    deletedFilter?: RecordStatusFilter,
    columnFilters?: RoleColumnFilters,
  ): Observable<OffsetPagedResponse<RoleSummary>> {
    return this.apiClient.get<OffsetPagedResponse<RoleSummary>>('/roles', {
      pageNumber,
      pageSize,
      search,
      deletedFilter,
      nameFilter: columnFilters?.nameFilter || undefined,
      descriptionFilter: columnFilters?.descriptionFilter || undefined,
    });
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
