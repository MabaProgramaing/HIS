import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateEmployeeLoanRequest, EmployeeLoan } from './loans.models';

@Injectable({ providedIn: 'root' })
export class LoanService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: string | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<EmployeeLoan>> {
    return this.apiClient.get<OffsetPagedResponse<EmployeeLoan>>('/hr/employee-loans', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<EmployeeLoan> {
    return this.apiClient.get<EmployeeLoan>(`/hr/employee-loans/${id}`);
  }

  create(request: CreateEmployeeLoanRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/employee-loans', request, idempotencyKey);
  }

  approve(id: string, approverId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/employee-loans/${id}/approve`, { approverId });
  }

  reject(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/employee-loans/${id}/reject`, { reason });
  }

  disburse(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/employee-loans/${id}/disburse`, {});
  }

  cancel(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/employee-loans/${id}/cancel`, { reason });
  }
}
