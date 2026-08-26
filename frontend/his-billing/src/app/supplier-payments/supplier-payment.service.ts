import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ApplySupplierCreditRequest,
  CancelSupplierPaymentRequest,
  RecordSupplierAdvanceRequest,
  RecordSupplierPaymentRequest,
  RefundSupplierCreditRequest,
  SupplierPayment,
} from './supplier-payment.models';

@Injectable({ providedIn: 'root' })
export class SupplierPaymentService {
  private readonly apiClient = inject(ApiClient);

  list(supplierId: string | null = null): Observable<SupplierPayment[]> {
    return this.apiClient.get<SupplierPayment[]>('/billing/supplier-payments', { supplierId: supplierId ?? undefined });
  }

  record(request: RecordSupplierPaymentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/supplier-payments', request, idempotencyKey);
  }

  cancel(id: string, request: CancelSupplierPaymentRequest, idempotencyKey: string): Observable<{ reversalJournalEntryId: string }> {
    return this.apiClient.post<{ reversalJournalEntryId: string }>(`/billing/supplier-payments/${id}/cancel`, request, idempotencyKey);
  }

  recordAdvance(request: RecordSupplierAdvanceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/supplier-payments/advance', request, idempotencyKey);
  }

  applyCredit(id: string, request: ApplySupplierCreditRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/supplier-payments/${id}/apply-credit`, request, idempotencyKey);
  }

  refundCredit(id: string, request: RefundSupplierCreditRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/supplier-payments/${id}/refund-credit`, request, idempotencyKey);
  }
}
