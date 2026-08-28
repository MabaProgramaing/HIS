import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AddBudgetLineRequest, Budget, BudgetLine, BudgetVsActualLine, CreateBudgetRequest } from './budget.models';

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

  vsActual(budgetId: string, fiscalPeriodId: string): Observable<BudgetVsActualLine[]> {
    return this.apiClient.get<BudgetVsActualLine[]>(`/billing/budgets/${budgetId}/vs-actual`, { fiscalPeriodId });
  }
}
