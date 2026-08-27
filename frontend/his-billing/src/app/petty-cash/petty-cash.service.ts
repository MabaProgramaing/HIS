import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreatePettyCashFundRequest,
  FundPettyCashRequest,
  PettyCashFund,
  PettyCashTransaction,
  RecordPettyCashExpenseRequest,
  ReplenishPettyCashFundRequest,
  SettlePettyCashFundRequest,
} from './petty-cash.models';

@Injectable({ providedIn: 'root' })
export class PettyCashService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<PettyCashFund[]> {
    return this.apiClient.get<PettyCashFund[]>('/billing/petty-cash-funds', { includeInactive });
  }

  create(request: CreatePettyCashFundRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/petty-cash-funds', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/petty-cash-funds/${id}/active`, { isActive });
  }

  getBalance(id: string): Observable<{ balance: number }> {
    return this.apiClient.get<{ balance: number }>(`/billing/petty-cash-funds/${id}/balance`);
  }

  listTransactions(fundId: string): Observable<PettyCashTransaction[]> {
    return this.apiClient.get<PettyCashTransaction[]>('/billing/petty-cash-transactions', { fundId });
  }

  fund(request: FundPettyCashRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/petty-cash-transactions/fund', request, idempotencyKey);
  }

  recordExpense(request: RecordPettyCashExpenseRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/petty-cash-transactions/expense', request, idempotencyKey);
  }

  replenish(request: ReplenishPettyCashFundRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/petty-cash-transactions/replenish', request, idempotencyKey);
  }

  settle(request: SettlePettyCashFundRequest, idempotencyKey: string): Observable<{ id: string | null }> {
    return this.apiClient.post<{ id: string | null }>('/billing/petty-cash-transactions/settle', request, idempotencyKey);
  }
}
