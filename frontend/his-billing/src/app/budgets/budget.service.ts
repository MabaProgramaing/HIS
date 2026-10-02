import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AddBudgetLineRequest, Budget, BudgetLine, BudgetVsActualLine, CreateBudgetRequest, CreateBudgetVersionRequest } from './budget.models';

@Injectable({ providedIn: 'root' })
export class BudgetService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<Budget[]> {
    return this.apiClient.get<Budget[]>('/billing/budgets');
  }

  create(request: CreateBudgetRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/budgets', request, idempotencyKey);
  }

  listLines(budgetId: string): Observable<BudgetLine[]> {
    return this.apiClient.get<BudgetLine[]>(`/billing/budgets/${budgetId}/lines`);
  }

  addLine(budgetId: string, request: AddBudgetLineRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/budgets/${budgetId}/lines`, request, idempotencyKey);
  }

  setLineAmount(budgetId: string, lineId: string, budgetedAmount: number): Observable<void> {
    return this.apiClient.put<void>(`/billing/budgets/${budgetId}/lines/${lineId}`, { budgetedAmount });
  }

  removeLine(budgetId: string, lineId: string): Observable<void> {
    return this.apiClient.delete<void>(`/billing/budgets/${budgetId}/lines/${lineId}`);
  }

  /** Makes a revision (replaces this budget) or a forecast (an estimate that never controls) from it, copying its lines. */
  createVersion(budgetId: string, request: CreateBudgetVersionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/budgets/${budgetId}/versions`, request, idempotencyKey);
  }

  vsActual(budgetId: string, fiscalPeriodId: string): Observable<BudgetVsActualLine[]> {
    return this.apiClient.get<BudgetVsActualLine[]>(`/billing/budgets/${budgetId}/vs-actual`, { fiscalPeriodId });
  }
}
