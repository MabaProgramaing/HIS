import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddBankStatementLineRequest,
  BankReconciliation,
  BankReconciliationSummary,
  CreateBankReconciliationRequest,
} from './bank-reconciliation.models';

@Injectable({ providedIn: 'root' })
export class BankReconciliationService {
  private readonly apiClient = inject(ApiClient);

  list(bankAccountId: string): Observable<BankReconciliationSummary[]> {
    return this.apiClient.get<BankReconciliationSummary[]>('/billing/bank-reconciliations', { bankAccountId });
  }

  get(id: string): Observable<BankReconciliation> {
    return this.apiClient.get<BankReconciliation>(`/billing/bank-reconciliations/${id}`);
  }

  create(request: CreateBankReconciliationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/bank-reconciliations', request, idempotencyKey);
  }

  addStatementLine(reconciliationId: string, request: AddBankStatementLineRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/bank-reconciliations/${reconciliationId}/statement-lines`, request, idempotencyKey);
  }

  /** @param format 'CSV' (plain text content) or 'Excel' (content is the file's bytes, Base64-encoded). */
  importStatementLines(reconciliationId: string, content: string, format: 'CSV' | 'Excel', idempotencyKey: string): Observable<{ imported: number }> {
    return this.apiClient.post<{ imported: number }>(`/billing/bank-reconciliations/${reconciliationId}/statement-lines/import`, { content, format }, idempotencyKey);
  }

  match(reconciliationId: string, lineId: string, bankTransactionIds: string[], idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/billing/bank-reconciliations/${reconciliationId}/statement-lines/${lineId}/match`,
      { bankTransactionIds },
      idempotencyKey,
    );
  }

  unmatch(reconciliationId: string, lineId: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/billing/bank-reconciliations/${reconciliationId}/statement-lines/${lineId}/unmatch`, {}, idempotencyKey);
  }

  complete(reconciliationId: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/billing/bank-reconciliations/${reconciliationId}/complete`, {}, idempotencyKey);
  }
}
