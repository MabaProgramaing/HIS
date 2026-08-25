import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { RecordSupplierPaymentRequest, SupplierPayment } from './supplier-payment.models';

@Injectable({ providedIn: 'root' })
export class SupplierPaymentService {
  private readonly apiClient = inject(ApiClient);

  list(supplierId: string | null = null): Observable<SupplierPayment[]> {
    return this.apiClient.get<SupplierPayment[]>('/billing/supplier-payments', { supplierId: supplierId ?? undefined });
  }

  record(request: RecordSupplierPaymentRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/supplier-payments', request, idempotencyKey);
  }
}
