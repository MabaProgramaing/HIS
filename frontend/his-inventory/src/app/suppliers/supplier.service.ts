import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateSupplierRequest, Supplier, UpdateSupplierRequest } from './supplier.models';
import { CreateSupplierItemRequest, SupplierItem, UpdateSupplierItemRequest } from './supplier-item.models';

@Injectable({ providedIn: 'root' })
export class SupplierService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false, search: string | null = null): Observable<Supplier[]> {
    return this.apiClient.get<Supplier[]>('/inventory/suppliers', {
      includeInactive,
      search: search ?? undefined,
    });
  }

  create(request: CreateSupplierRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/suppliers', request, idempotencyKey);
  }

  update(request: UpdateSupplierRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/suppliers/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/suppliers/${id}/active`, { isActive });
  }


  listCatalog(supplierId: string): Observable<SupplierItem[]> {
    return this.apiClient.get<SupplierItem[]>('/inventory/supplier-items', { supplierId });
  }

  /** The other way round: every supplier that lists one item. The endpoint already filters on it. */
  listSuppliersForItem(itemId: string): Observable<SupplierItem[]> {
    return this.apiClient.get<SupplierItem[]>('/inventory/supplier-items', { itemId });
  }

  addCatalogItem(request: CreateSupplierItemRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/supplier-items', request, idempotencyKey);
  }

  updateCatalogItem(id: string, request: UpdateSupplierItemRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/supplier-items/${id}`, request);
  }

  removeCatalogItem(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/inventory/supplier-items/${id}`);
  }
}
