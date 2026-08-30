import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  DuplicateEmployee,
  Employee,
  EmployeeCredentialCompliance,
  HireEmployeeRequest,
  RehireEmployeeRequest,
  TransferEmployeeRequest,
  UpdateEmployeeContactInfoRequest,
  UpdateEmployeePersonalInfoRequest,
} from './employee.models';

@Injectable({ providedIn: 'root' })
export class EmployeeService {
  private readonly apiClient = inject(ApiClient);

  list(
    facilityId: string | null,
    orgUnitId: string | null,
    search: string | null,
    includeInactive: boolean,
    pageNumber: number,
    pageSize = 20,
  ): Observable<OffsetPagedResponse<Employee>> {
    return this.apiClient.get<OffsetPagedResponse<Employee>>('/hr/employees', {
      facilityId: facilityId ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
      search: search ?? undefined,
      includeInactive,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<Employee> {
    return this.apiClient.get<Employee>(`/hr/employees/${id}`);
  }

  hire(request: HireEmployeeRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/employees', request, idempotencyKey);
  }

  rehire(request: RehireEmployeeRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/employees/rehire', request, idempotencyKey);
  }

  updatePersonalInfo(request: UpdateEmployeePersonalInfoRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/employees/${request.id}/personal-info`, request);
  }

  updateContactInfo(request: UpdateEmployeeContactInfoRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/employees/${request.id}/contact-info`, request);
  }

  transfer(request: TransferEmployeeRequest): Observable<void> {
    return this.apiClient.post<void>(`/hr/employees/${request.id}/transfer`, request);
  }

  setStatus(id: string, status: number): Observable<void> {
    return this.apiClient.put<void>(`/hr/employees/${id}/status`, { id, status });
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/employees/${id}/active`, { isActive });
  }

  getCredentialCompliance(id: string): Observable<EmployeeCredentialCompliance> {
    return this.apiClient.get<EmployeeCredentialCompliance>(`/hr/employees/${id}/credential-compliance`);
  }

  findDuplicates(id: string): Observable<DuplicateEmployee[]> {
    return this.apiClient.get<DuplicateEmployee[]>(`/hr/employees/${id}/duplicate-candidates`);
  }

  linkAppUser(id: string, appUserId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/employees/${id}/app-user`, { appUserId });
  }

  /** The workflow platform's minimal active-user directory, reused here for the account-link picker. */
  listAssignableUsers(): Observable<{ id: string; username: string }[]> {
    return this.apiClient.get<{ id: string; username: string }[]>('/workflow/delegations/assignable-users');
  }
}
