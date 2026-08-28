import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateSupplierReturnRequest,
  PendingInspection,
  QualityInspection,
  QualityInspectionSummary,
  QuarantinedStock,
  RecordQualityInspectionRequest,
  ReleaseQuarantinedStockRequest,
  SetDispositionRequest,
  SupplierReturn,
  SupplierReturnStatus,
  SupplierReturnSummary,
} from './quality.models';

@Injectable({ providedIn: 'root' })
export class QualityInspectionService {
  private readonly apiClient = inject(ApiClient);

  list(search: string | null, afterId: string | null, goodsReceiptId?: string | null): Observable<PaginatedResponse<QualityInspectionSummary>> {
    return this.apiClient.get<PaginatedResponse<QualityInspectionSummary>>('/inventory/quality-inspections', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      goodsReceiptId: goodsReceiptId ?? undefined,
    });
  }

  listPending(warehouseId?: string | null): Observable<PendingInspection[]> {
    return this.apiClient.get<PendingInspection[]>('/inventory/quality-inspections/pending', {
      warehouseId: warehouseId ?? undefined,
    });
  }

  getById(id: string): Observable<QualityInspection> {
    return this.apiClient.get<QualityInspection>(`/inventory/quality-inspections/${id}`);
  }

  record(request: RecordQualityInspectionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/quality-inspections', request, idempotencyKey);
  }

  setDisposition(id: string, lineId: string, request: SetDispositionRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/inventory/quality-inspections/${id}/lines/${lineId}/disposition`,
      request,
      idempotencyKey,
    );
  }
}

@Injectable({ providedIn: 'root' })
export class QuarantineService {
  private readonly apiClient = inject(ApiClient);

  list(warehouseId?: string | null, includeRejected = true): Observable<QuarantinedStock[]> {
    return this.apiClient.get<QuarantinedStock[]>('/inventory/quarantine', {
      warehouseId: warehouseId ?? undefined,
      includeRejected,
    });
  }

  release(request: ReleaseQuarantinedStockRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>('/inventory/quarantine/release', request, idempotencyKey);
  }
}

@Injectable({ providedIn: 'root' })
export class SupplierReturnService {
  private readonly apiClient = inject(ApiClient);

  list(
    search: string | null,
    afterId: string | null,
    status?: SupplierReturnStatus | null,
    supplierId?: string | null,
  ): Observable<PaginatedResponse<SupplierReturnSummary>> {
    return this.apiClient.get<PaginatedResponse<SupplierReturnSummary>>('/inventory/supplier-returns', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      status: status ?? undefined,
      supplierId: supplierId ?? undefined,
    });
  }

  getById(id: string): Observable<SupplierReturn> {
    return this.apiClient.get<SupplierReturn>(`/inventory/supplier-returns/${id}`);
  }

  create(request: CreateSupplierReturnRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/supplier-returns', request, idempotencyKey);
  }

  complete(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/supplier-returns/${id}/complete`, {}, idempotencyKey);
  }

  cancel(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/supplier-returns/${id}/cancel`, {}, idempotencyKey);
  }
}
