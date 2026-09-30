import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateDepartmentRequest, Department } from './department.models';

@Injectable({ providedIn: 'root' })
export class DepartmentService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Department[]> {
    return this.apiClient.get<Department[]>('/billing/departments', { includeInactive });
  }

  create(request: CreateDepartmentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/departments', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/departments/${id}/active`, { isActive });
  }
}
