import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CustomerPayment, RecordCustomerPaymentRequest } from './customer-payment.models';

@Injectable({ providedIn: 'root' })
export class CustomerPaymentService {
  private readonly apiClient = inject(ApiClient);

  list(customerId: string | null = null): Observable<CustomerPayment[]> {
    return this.apiClient.get<CustomerPayment[]>('/billing/customer-payments', { customerId: customerId ?? undefined });
  }

  record(request: RecordCustomerPaymentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/customer-payments', request, idempotencyKey);
  }
}
