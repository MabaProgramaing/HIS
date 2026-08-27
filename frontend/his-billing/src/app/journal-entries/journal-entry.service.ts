import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateJournalEntryRequest,
  JournalEntryDetail,
  JournalEntrySummary,
  ReverseJournalEntryRequest,
} from './journal-entry.models';

@Injectable({ providedIn: 'root' })
export class JournalEntryService {
  private readonly apiClient = inject(ApiClient);

  list(fiscalPeriodId: string | null = null): Observable<JournalEntrySummary[]> {
    return this.apiClient.get<JournalEntrySummary[]>('/billing/journal-entries', {
      fiscalPeriodId: fiscalPeriodId ?? undefined,
    });
  }

  getById(id: string): Observable<JournalEntryDetail> {
    return this.apiClient.get<JournalEntryDetail>(`/billing/journal-entries/${id}`);
  }

  create(request: CreateJournalEntryRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/journal-entries', request, idempotencyKey);
  }

  submitForApproval(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/journal-entries/${id}/submit`, {});
  }

  approve(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/journal-entries/${id}/approve`, {});
  }

  post(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/journal-entries/${id}/post`, {});
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/journal-entries/${id}/cancel`, {});
  }

  reverse(id: string, request: ReverseJournalEntryRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/journal-entries/${id}/reverse`, request, idempotencyKey);
  }
}
