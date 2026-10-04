import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CancelCustomerCreditNoteRequest,
  CreateSalesInvoiceRequest,
  CustomerCreditNote,
  IssueCustomerCreditNoteRequest,
  SalesInvoice,
} from './sales-invoice.models';

@Injectable({ providedIn: 'root' })
export class SalesInvoiceService {
  private readonly apiClient = inject(ApiClient);

  list(customerId: string | null = null): Observable<SalesInvoice[]> {
    return this.apiClient.get<SalesInvoice[]>('/billing/sales-invoices', { customerId: customerId ?? undefined });
  }

  create(request: CreateSalesInvoiceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/sales-invoices', request, idempotencyKey);
  }

  post(id: string, overrideCreditLimit = false, overrideSalesControls = false): Observable<void> {
    const flags = [overrideCreditLimit ? 'overrideCreditLimit=true' : '', overrideSalesControls ? 'overrideSalesControls=true' : ''].filter(Boolean);
    const query = flags.length > 0 ? `?${flags.join('&')}` : '';
    return this.apiClient.put<void>(`/billing/sales-invoices/${id}/post${query}`, {});
  }

  void(id: string, voidDate: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/sales-invoices/${id}/void`, { voidDate });
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/sales-invoices/${id}/cancel`, {});
  }

  issueCreditNote(id: string, request: IssueCustomerCreditNoteRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/sales-invoices/${id}/credit-note`, request, idempotencyKey);
  }

  listCreditNotes(invoiceId: string): Observable<CustomerCreditNote[]> {
    return this.apiClient.get<CustomerCreditNote[]>(`/billing/sales-invoices/${invoiceId}/credit-notes`);
  }

  cancelCreditNote(creditNoteId: string, request: CancelCustomerCreditNoteRequest, idempotencyKey: string): Observable<{ reversalJournalEntryId: string }> {
    return this.apiClient.post<{ reversalJournalEntryId: string }>(`/billing/sales-invoices/credit-notes/${creditNoteId}/cancel`, request, idempotencyKey);
  }

  assignSalesperson(id: string, salespersonId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/sales-invoices/${id}/salesperson`, { salespersonId });
  }
}
