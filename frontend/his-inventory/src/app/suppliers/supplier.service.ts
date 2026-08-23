import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateSupplierRequest, Supplier } from './supplier.models';

@Injectable({ providedIn: 'root' })
export class SupplierService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<Supplier[]> {
    return this.apiClient.get<Supplier[]>('/api/v1/inventory/suppliers');
  }

  create(request: CreateSupplierRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/api/v1/inventory/suppliers', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/api/v1/inventory/suppliers/${id}/active`, { isActive });
  }
}
