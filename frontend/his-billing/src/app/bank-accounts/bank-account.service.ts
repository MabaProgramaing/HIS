import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  BankAccount,
  BankTransaction,
  CreateBankAccountRequest,
  RecordBankDepositRequest,
  RecordBankTransferRequest,
  RecordBankWithdrawalRequest,
} from './bank-account.models';

@Injectable({ providedIn: 'root' })
export class BankAccountService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<BankAccount[]> {
    return this.apiClient.get<BankAccount[]>('/billing/bank-accounts', { includeInactive });
  }

  create(request: CreateBankAccountRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/bank-accounts', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/bank-accounts/${id}/active`, { isActive });
  }

  listTransactions(bankAccountId: string): Observable<BankTransaction[]> {
    return this.apiClient.get<BankTransaction[]>('/billing/bank-transactions', { bankAccountId });
  }

  deposit(request: RecordBankDepositRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/bank-transactions/deposit', request, idempotencyKey);
  }

  withdraw(request: RecordBankWithdrawalRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/bank-transactions/withdrawal', request, idempotencyKey);
  }

  transfer(request: RecordBankTransferRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>('/billing/bank-transactions/transfer', request, idempotencyKey);
  }
}
