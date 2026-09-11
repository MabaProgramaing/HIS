import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AddAsnLineRequest, Asn, AsnStatus, AsnSummary, CreateAsnRequest, ReceiveAsnRequest } from './asn.models';

@Injectable({ providedIn: 'root' })
export class AsnService {
  private readonly apiClient = inject(ApiClient);

  list(filters: {
    purchaseOrderId?: string | null;
    supplierId?: string | null;
    warehouseId?: string | null;
    status?: AsnStatus | null;
    search?: string | null;
  }): Observable<AsnSummary[]> {
    return this.apiClient.get<AsnSummary[]>('/inventory/asns', {
      purchaseOrderId: filters.purchaseOrderId ?? undefined,
      supplierId: filters.supplierId ?? undefined,
      warehouseId: filters.warehouseId ?? undefined,
      status: filters.status ?? undefined,
      search: filters.search || undefined,
    });
  }

  getById(id: string): Observable<Asn> {
    return this.apiClient.get<Asn>(`/inventory/asns/${id}`);
  }

  create(request: CreateAsnRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/asns', request, idempotencyKey);
  }

  addLine(request: AddAsnLineRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/inventory/asns/${request.id}/lines`, request, idempotencyKey);
  }

  removeLine(id: string, lineId: string): Observable<void> {
    return this.apiClient.delete<void>(`/inventory/asns/${id}/lines/${lineId}`);
  }

  announce(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/asns/${id}/announce`, {}, idempotencyKey);
  }

  cancel(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/asns/${id}/cancel`, {}, idempotencyKey);
  }

  /** Raises the goods receipt from the announced lines; the result is the receipt's id. */
  receive(request: ReceiveAsnRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/inventory/asns/${request.id}/receive`, request, idempotencyKey);
  }
}
