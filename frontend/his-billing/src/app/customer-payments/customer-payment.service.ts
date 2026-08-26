import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ApplyCustomerCreditRequest,
  CancelCustomerPaymentRequest,
  CustomerPayment,
  RecordCustomerAdvanceRequest,
  RecordCustomerPaymentRequest,
  RefundCustomerCreditRequest,
} from './customer-payment.models';

@Injectable({ providedIn: 'root' })
export class CustomerPaymentService {
  private readonly apiClient = inject(ApiClient);

  list(customerId: string | null = null): Observable<CustomerPayment[]> {
    return this.apiClient.get<CustomerPayment[]>('/billing/customer-payments', { customerId: customerId ?? undefined });
  }

  record(request: RecordCustomerPaymentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/customer-payments', request, idempotencyKey);
  }

  cancel(id: string, request: CancelCustomerPaymentRequest, idempotencyKey: string): Observable<{ reversalJournalEntryId: string }> {
    return this.apiClient.post<{ reversalJournalEntryId: string }>(`/billing/customer-payments/${id}/cancel`, request, idempotencyKey);
  }

  recordAdvance(request: RecordCustomerAdvanceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/customer-payments/advance', request, idempotencyKey);
  }

  applyCredit(id: string, request: ApplyCustomerCreditRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/customer-payments/${id}/apply-credit`, request, idempotencyKey);
  }

  refundCredit(id: string, request: RefundCustomerCreditRequest, idempotencyKey: string): Observable<{ journalEntryId: string }> {
    return this.apiClient.post<{ journalEntryId: string }>(`/billing/customer-payments/${id}/refund-credit`, request, idempotencyKey);
  }
}
