import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiClient } from '../http/api-client.service';
import type { OffsetPagedResponse } from '../models/offset-paged-response.model';
import type { AppUserSummary, CreateAppUserRequest } from './admin.models';

@Injectable({ providedIn: 'root' })
export class AppUsersAdminService {
  private readonly apiClient = inject(ApiClient);

  list(pageNumber: number, pageSize: number): Observable<OffsetPagedResponse<AppUserSummary>> {
    return this.apiClient.get<OffsetPagedResponse<AppUserSummary>>('/app-users', { pageNumber, pageSize });
  }

  getById(id: string): Observable<AppUserSummary> {
    return this.apiClient.get<AppUserSummary>(`/app-users/${id}`);
  }

  create(request: CreateAppUserRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/app-users', request);
  }

  assignRole(userId: string, roleName: string): Observable<void> {
    return this.apiClient.post<void>(`/app-users/${userId}/roles`, { roleName });
  }

  removeRole(userId: string, roleId: string): Observable<void> {
    return this.apiClient.delete<void>(`/app-users/${userId}/roles/${roleId}`);
  }
}
