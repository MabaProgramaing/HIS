import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddSupplierContractLineRequest,
  CreateSupplierContractRequest,
  PriceVarianceLine,
  RepriceRequest,
  SupplierContract,
  SupplierContractDetail,
  SupplierContractStatus,
} from './supplier-contract.models';

export interface SupplierContractFilters {
  supplierId?: string | null;
  status?: SupplierContractStatus | null;
  /** Only contracts in force today, effective dates included — not merely status Active. */
  activeOnly?: boolean;
}

@Injectable({ providedIn: 'root' })
export class SupplierContractService {
  private readonly apiClient = inject(ApiClient);

  list(filters: SupplierContractFilters = {}): Observable<SupplierContract[]> {
    return this.apiClient.get<SupplierContract[]>('/inventory/supplier-contracts', {
      supplierId: filters.supplierId ?? undefined,
      status: filters.status ?? undefined,
      activeOnly: filters.activeOnly ? true : undefined,
    });
  }

  get(id: string): Observable<SupplierContractDetail> {
    return this.apiClient.get<SupplierContractDetail>(`/inventory/supplier-contracts/${id}`);
  }

  listPriceVariances(supplierId: string | null): Observable<PriceVarianceLine[]> {
    return this.apiClient.get<PriceVarianceLine[]>('/inventory/supplier-contracts/price-variances', {
      supplierId: supplierId ?? undefined,
    });
  }

  create(request: CreateSupplierContractRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/supplier-contracts', request, idempotencyKey);
  }

  addLine(id: string, request: AddSupplierContractLineRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/inventory/supplier-contracts/${id}/lines`, request, idempotencyKey);
  }

  addVolumeBreak(
    id: string,
    lineId: string,
    minimumQuantity: number,
    price: number,
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(
      `/inventory/supplier-contracts/${id}/lines/${lineId}/volume-breaks`,
      { minimumQuantity, price },
      idempotencyKey,
    );
  }

  /** Closes the current price and opens a successor — never an overwrite (spec §27.3). */
  reprice(id: string, request: RepriceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/inventory/supplier-contracts/${id}/reprice`, request, idempotencyKey);
  }

  activate(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/supplier-contracts/${id}/activate`, {}, idempotencyKey);
  }

  terminate(id: string, reason: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/supplier-contracts/${id}/terminate`, { reason }, idempotencyKey);
  }
}
