import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CancelCustomerPaymentRequest,
  CustomerPayment,
  RecordCustomerAdvanceRequest,
  RecordCustomerPaymentRequest,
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
}
