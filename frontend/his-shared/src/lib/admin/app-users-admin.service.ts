import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client.service';
import type { OffsetPagedResponse } from '../models/offset-paged-response.model';
import type { RecordStatusFilter } from '../ui/data-table/data-table.models';
import type { AppUserSummary, CreateAppUserRequest, UpdateAppUserRequest } from './admin.models';

/** The per-column filters the Users list's filterable columns (Username/Email/Roles) narrow on, ANDed on top of `search`. */
export interface AppUserColumnFilters {
  usernameFilter?: string;
  emailFilter?: string;
  rolesFilter?: string;
}

@Injectable({ providedIn: 'root' })
export class AppUsersAdminService {
  private readonly apiClient = inject(ApiClient);

  list(
    pageNumber: number,
    pageSize: number,
    search?: string,
    deletedFilter?: RecordStatusFilter,
    columnFilters?: AppUserColumnFilters,
  ): Observable<OffsetPagedResponse<AppUserSummary>> {
    return this.apiClient.get<OffsetPagedResponse<AppUserSummary>>('/app-users', {
      pageNumber,
      pageSize,
      search,
      deletedFilter,
      usernameFilter: columnFilters?.usernameFilter || undefined,
      emailFilter: columnFilters?.emailFilter || undefined,
      rolesFilter: columnFilters?.rolesFilter || undefined,
    });
  }

  getById(id: string): Observable<AppUserSummary> {
    return this.apiClient.get<AppUserSummary>(`/app-users/${id}`);
  }

  create(request: CreateAppUserRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/app-users', request);
  }

  update(id: string, request: UpdateAppUserRequest): Observable<void> {
    return this.apiClient.put<void>(`/app-users/${id}`, request);
  }

  setActiveStatus(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.patch<void>(`/app-users/${id}/status`, { isActive });
  }

  assignRole(userId: string, roleName: string): Observable<void> {
    return this.apiClient.post<void>(`/app-users/${userId}/roles`, { roleName });
  }

  removeRole(userId: string, roleId: string): Observable<void> {
    return this.apiClient.delete<void>(`/app-users/${userId}/roles/${roleId}`);
  }
}
