import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePayrollRunRequest, PayrollRun, PayrollRunApproval } from './payroll-runs.models';

@Injectable({ providedIn: 'root' })
export class PayrollRunService {
  private readonly apiClient = inject(ApiClient);

  list(facilityId: string | null, status: string | null): Observable<PayrollRun[]> {
    return this.apiClient.get<PayrollRun[]>('/hr/payroll-runs', { facilityId: facilityId ?? undefined, status: status ?? undefined });
  }

  getById(id: string): Observable<PayrollRun> {
    return this.apiClient.get<PayrollRun>(`/hr/payroll-runs/${id}`);
  }

  listApprovals(id: string): Observable<PayrollRunApproval[]> {
    return this.apiClient.get<PayrollRunApproval[]>(`/hr/payroll-runs/${id}/approvals`);
  }

  create(request: CreatePayrollRunRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/payroll-runs', request, idempotencyKey);
  }

  startDataCollection(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-runs/${id}/start-data-collection`, {});
  }

  calculate(id: string): Observable<number> {
    return this.apiClient.post<number>(`/hr/payroll-runs/${id}/calculate`, {}, crypto.randomUUID());
  }

  validate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-runs/${id}/validate`, {});
  }

  completeExceptionReview(id: string, acknowledgeExceptions: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-runs/${id}/complete-exception-review`, { acknowledgeExceptions });
  }

  submitForApproval(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-runs/${id}/submit-for-approval`, {});
  }

  approve(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-runs/${id}/approve`, { approverId, comments });
  }

  reject(id: string, approverId: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-runs/${id}/reject`, { approverId, reason });
  }

  lock(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-runs/${id}/lock`, {});
  }

  post(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-runs/${id}/post`, {});
  }

  cancel(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/payroll-runs/${id}/cancel`, { reason });
  }

  reverse(id: string, reversalRunNumber: string, reason: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/payroll-runs/${id}/reverse`, { reversalRunNumber, reason }, crypto.randomUUID());
  }
}
