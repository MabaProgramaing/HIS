import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateSupplierRequest, SetProcurementStatusRequest, Supplier, SupplierInvoiceAccuracy } from './supplier.models';

@Injectable({ providedIn: 'root' })
export class SupplierService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Supplier[]> {
    return this.apiClient.get<Supplier[]>('/billing/suppliers', { includeInactive });
  }

  create(request: CreateSupplierRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/suppliers', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/suppliers/${id}/active`, { isActive });
  }

  setProcurementStatus(id: string, request: SetProcurementStatusRequest): Observable<void> {
    return this.apiClient.put<void>(`/billing/suppliers/${id}/procurement-status`, request);
  }

  setCurrency(id: string, currencyCode: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/suppliers/${id}/currency`, { currencyCode });
  }

  setPurchaseLimit(id: string, limit: number | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/suppliers/${id}/purchase-limit`, { limit });
  }

  invoiceAccuracy(): Observable<SupplierInvoiceAccuracy[]> {
    return this.apiClient.get<SupplierInvoiceAccuracy[]>('/billing/suppliers/invoice-accuracy');
  }
}
