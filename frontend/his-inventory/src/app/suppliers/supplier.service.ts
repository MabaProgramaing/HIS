import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateSupplierRequest, Supplier, SupplierScorecard, UpdateSupplierRequest } from './supplier.models';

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

  getScorecard(id: string): Observable<SupplierScorecard> {
    return this.apiClient.get<SupplierScorecard>(`/inventory/suppliers/${id}/scorecard`);
  }

  listScorecards(includeInactive = false): Observable<SupplierScorecard[]> {
    return this.apiClient.get<SupplierScorecard[]>('/inventory/ledger/supplier-scorecards', { includeInactive });
  }
}
