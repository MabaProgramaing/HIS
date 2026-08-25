import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateEmployeeDependentRequest, EmployeeDependent, UpdateEmployeeDependentRequest } from './employee-dependents.models';

@Injectable({ providedIn: 'root' })
export class EmployeeDependentService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string): Observable<EmployeeDependent[]> {
    return this.apiClient.get<EmployeeDependent[]>('/hr/employee-dependents', { employeeId });
  }

  create(request: CreateEmployeeDependentRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/employee-dependents', request, idempotencyKey);
  }

  update(id: string, request: UpdateEmployeeDependentRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/employee-dependents/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/employee-dependents/${id}/active`, { isActive });
  }
}
