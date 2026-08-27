import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { EmployeeAccessStatus } from './access-management.models';

@Injectable({ providedIn: 'root' })
export class AccessManagementService {
  private readonly apiClient = inject(ApiClient);

  getStatus(employeeId: string): Observable<EmployeeAccessStatus> {
    return this.apiClient.get<EmployeeAccessStatus>(`/hr/access-management/employees/${employeeId}/status`);
  }

  link(employeeId: string, userId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/access-management/employees/${employeeId}/link`, { userId });
  }

  unlink(employeeId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/access-management/employees/${employeeId}/unlink`, {});
  }

  provision(employeeId: string, username: string, password: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/access-management/employees/${employeeId}/provision`, { username, password });
  }

  revoke(employeeId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/access-management/employees/${employeeId}/revoke`, {});
  }
}
