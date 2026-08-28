import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  BounceChequeRequest,
  CancelChequeRequest,
  Cheque,
  DepositIncomingChequeRequest,
  IssueOutgoingChequeRequest,
  RecordIncomingChequeRequest,
} from './cheque.models';

@Injectable({ providedIn: 'root' })
export class ChequeService {
  private readonly apiClient = inject(ApiClient);

  list(bankAccountId: string | null = null, direction: string | null = null): Observable<Cheque[]> {
    return this.apiClient.get<Cheque[]>('/billing/cheques', { bankAccountId: bankAccountId ?? undefined, direction: direction ?? undefined });
  }

  issueOutgoing(request: IssueOutgoingChequeRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/cheques/outgoing', request, idempotencyKey);
  }

  recordIncoming(request: RecordIncomingChequeRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/cheques/incoming', request, idempotencyKey);
  }

  deposit(id: string, request: DepositIncomingChequeRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/cheques/${id}/deposit`, request, idempotencyKey);
  }

  clear(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/billing/cheques/${id}/clear`, {}, idempotencyKey);
  }

  bounce(id: string, request: BounceChequeRequest, idempotencyKey: string): Observable<{ reversalJournalEntryId: string }> {
    return this.apiClient.post<{ reversalJournalEntryId: string }>(`/billing/cheques/${id}/bounce`, request, idempotencyKey);
  }

  cancel(id: string, request: CancelChequeRequest, idempotencyKey: string): Observable<{ reversalJournalEntryId: string | null }> {
    return this.apiClient.post<{ reversalJournalEntryId: string | null }>(`/billing/cheques/${id}/cancel`, request, idempotencyKey);
  }
}
