import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CancelSupplierDebitNoteRequest,
  CreatePurchaseInvoiceRequest,
  IssueSupplierDebitNoteRequest,
  LinkGoodsReceiptRequest,
  OverrideMatchRequest,
  PurchaseInvoice,
  SupplierDebitNote,
  UnlinkedPurchaseInvoiceReference,
} from './purchase-invoice.models';

@Injectable({ providedIn: 'root' })
export class PurchaseInvoiceService {
  private readonly apiClient = inject(ApiClient);

  list(supplierId: string | null = null): Observable<PurchaseInvoice[]> {
    return this.apiClient.get<PurchaseInvoice[]>('/billing/purchase-invoices', { supplierId: supplierId ?? undefined });
  }

  create(request: CreatePurchaseInvoiceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/purchase-invoices', request, idempotencyKey);
  }

  listUnlinkedGoodsReceipts(): Observable<UnlinkedPurchaseInvoiceReference[]> {
    return this.apiClient.get<UnlinkedPurchaseInvoiceReference[]>('/billing/purchase-invoices/unlinked-goods-receipts');
  }

  linkGoodsReceipt(id: string, request: LinkGoodsReceiptRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/purchase-invoices/${id}/link-goods-receipt`, request);
  }

  /** Links a freight/customs/insurance invoice to the landed cost it bills; with no id the matching one is found. */
  linkLandedCost(id: string, landedCostAllocationId: string | null): Observable<{ landedCostAllocationId: string }> {
    return this.apiClient.put<{ landedCostAllocationId: string }>(`/billing/purchase-invoices/${id}/link-landed-cost`, { landedCostAllocationId });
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

  listDebitNotes(invoiceId: string): Observable<SupplierDebitNote[]> {
    return this.apiClient.get<SupplierDebitNote[]>(`/billing/purchase-invoices/${invoiceId}/debit-notes`);
  }

  cancelDebitNote(debitNoteId: string, request: CancelSupplierDebitNoteRequest, idempotencyKey: string): Observable<{ reversalJournalEntryId: string }> {
    return this.apiClient.post<{ reversalJournalEntryId: string }>(`/billing/purchase-invoices/debit-notes/${debitNoteId}/cancel`, request, idempotencyKey);
  }

  overrideMatch(id: string, request: OverrideMatchRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/purchase-invoices/${id}/override-match`, request);
  }
}
