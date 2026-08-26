import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePurchaseInvoiceRequest, IssueSupplierDebitNoteRequest, PurchaseInvoice } from './purchase-invoice.models';

@Injectable({ providedIn: 'root' })
export class PurchaseInvoiceService {
  private readonly apiClient = inject(ApiClient);

  list(supplierId: string | null = null): Observable<PurchaseInvoice[]> {
    return this.apiClient.get<PurchaseInvoice[]>('/billing/purchase-invoices', { supplierId: supplierId ?? undefined });
  }

  create(request: CreatePurchaseInvoiceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/purchase-invoices', request, idempotencyKey);
  }

  post(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/purchase-invoices/${id}/post`, {});
  }

  void(id: string, voidDate: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/purchase-invoices/${id}/void`, { voidDate });
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/billing/purchase-invoices/${id}/cancel`, {});
  }

  issueDebitNote(id: string, request: IssueSupplierDebitNoteRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/purchase-invoices/${id}/debit-note`, request, idempotencyKey);
  }
}
