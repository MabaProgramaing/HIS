import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateExpenseClaimRequest, ExpenseClaim, ExpenseClaimApproval, ExpenseClaimLine, ExpenseClaimLineRequest } from './expense-claims.models';

@Injectable({ providedIn: 'root' })
export class ExpenseClaimService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, status: string | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<ExpenseClaim>> {
    return this.apiClient.get<OffsetPagedResponse<ExpenseClaim>>('/hr/expense-claims', {
      employeeId: employeeId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<ExpenseClaim> {
    return this.apiClient.get<ExpenseClaim>(`/hr/expense-claims/${id}`);
  }

  listLines(id: string): Observable<ExpenseClaimLine[]> {
    return this.apiClient.get<ExpenseClaimLine[]>(`/hr/expense-claims/${id}/lines`);
  }

  listApprovals(id: string): Observable<ExpenseClaimApproval[]> {
    return this.apiClient.get<ExpenseClaimApproval[]>(`/hr/expense-claims/${id}/approvals`);
  }

  create(request: CreateExpenseClaimRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/expense-claims', request, idempotencyKey);
  }

  addLine(claimId: string, request: ExpenseClaimLineRequest): Observable<string> {
    return this.apiClient.post<string>(`/hr/expense-claims/${claimId}/lines`, request);
  }

  removeLine(lineId: string): Observable<void> {
    return this.apiClient.delete<void>(`/hr/expense-claims/lines/${lineId}`);
  }

  submit(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/expense-claims/${id}/submit`, {});
  }

  approve(id: string, approverId: string, comments: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/expense-claims/${id}/approve`, { approverId, comments });
  }

  reject(id: string, approverId: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/expense-claims/${id}/reject`, { approverId, reason });
  }

  cancel(id: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/expense-claims/${id}/cancel`, { reason });
  }

  reimburse(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/expense-claims/${id}/reimburse`, {});
  }
}
