import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ConfirmPickRequest,
  CreateDepartmentRequisitionRequest,
  CreateStockTransferRequest,
  DepartmentRequisition,
  DepartmentRequisitionStatus,
  DepartmentRequisitionSummary,
  PickList,
  PickListStatus,
  PickListSummary,
  StockTransfer,
  StockTransferStatus,
  StockTransferSummary,
  TransferDiscrepancyResolution,
  TransferLineQuantityInput,
} from './distribution.models';

export interface RequisitionListFilters {
  status?: DepartmentRequisitionStatus | null;
  supplyingWarehouseId?: string | null;
  requestingWarehouseId?: string | null;
  backorderedOnly?: boolean | null;
}

@Injectable({ providedIn: 'root' })
export class DepartmentRequisitionService {
  private readonly apiClient = inject(ApiClient);

  list(
    search: string | null,
    afterId: string | null,
    filters: RequisitionListFilters = {},
  ): Observable<PaginatedResponse<DepartmentRequisitionSummary>> {
    return this.apiClient.get<PaginatedResponse<DepartmentRequisitionSummary>>('/inventory/department-requisitions', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      status: filters.status ?? undefined,
      supplyingWarehouseId: filters.supplyingWarehouseId ?? undefined,
      requestingWarehouseId: filters.requestingWarehouseId ?? undefined,
      backorderedOnly: filters.backorderedOnly ?? undefined,
    });
  }

  getById(id: string): Observable<DepartmentRequisition> {
    return this.apiClient.get<DepartmentRequisition>(`/inventory/department-requisitions/${id}`);
  }

  create(request: CreateDepartmentRequisitionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/department-requisitions', request, idempotencyKey);
  }

  submit(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/department-requisitions/${id}/submit`, {}, idempotencyKey);
  }

  approve(id: string, approved: boolean, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/department-requisitions/${id}/approve`, { approved }, idempotencyKey);
  }

  recordUnfulfilled(id: string, lineId: string, quantity: number, reason: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/inventory/department-requisitions/${id}/lines/${lineId}/unfulfilled`,
      { quantity, reason },
      idempotencyKey,
    );
  }

  confirmReceipt(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/department-requisitions/${id}/confirm-receipt`, {}, idempotencyKey);
  }

  close(id: string, explanation: string | null, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/department-requisitions/${id}/close`, { explanation }, idempotencyKey);
  }

  cancel(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/department-requisitions/${id}/cancel`, {}, idempotencyKey);
  }
}

@Injectable({ providedIn: 'root' })
export class PickingService {
  private readonly apiClient = inject(ApiClient);

  list(status?: PickListStatus | null, supplyingWarehouseId?: string | null): Observable<PickListSummary[]> {
    return this.apiClient.get<PickListSummary[]>('/inventory/pick-lists', {
      status: status ?? undefined,
      supplyingWarehouseId: supplyingWarehouseId ?? undefined,
    });
  }

  getById(id: string): Observable<PickList> {
    return this.apiClient.get<PickList>(`/inventory/pick-lists/${id}`);
  }

  generate(departmentRequisitionId: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/pick-lists', { departmentRequisitionId }, idempotencyKey);
  }

  confirmPick(id: string, lineId: string, request: ConfirmPickRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/pick-lists/${id}/lines/${lineId}/confirm`, request, idempotencyKey);
  }

  markUnavailable(id: string, lineId: string, reason: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/pick-lists/${id}/lines/${lineId}/unavailable`, { reason }, idempotencyKey);
  }

  issue(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/pick-lists/${id}/issue`, {}, idempotencyKey);
  }
}

@Injectable({ providedIn: 'root' })
export class StockTransferService {
  private readonly apiClient = inject(ApiClient);

  list(
    search: string | null,
    afterId: string | null,
    status?: StockTransferStatus | null,
    withDiscrepanciesOnly?: boolean | null,
  ): Observable<PaginatedResponse<StockTransferSummary>> {
    return this.apiClient.get<PaginatedResponse<StockTransferSummary>>('/inventory/stock-transfers', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      status: status ?? undefined,
      withDiscrepanciesOnly: withDiscrepanciesOnly ?? undefined,
    });
  }

  getById(id: string): Observable<StockTransfer> {
    return this.apiClient.get<StockTransfer>(`/inventory/stock-transfers/${id}`);
  }

  create(request: CreateStockTransferRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/stock-transfers', request, idempotencyKey);
  }

  approve(id: string, approved: boolean, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/stock-transfers/${id}/approve`, { approved }, idempotencyKey);
  }

  dispatch(id: string, lines: TransferLineQuantityInput[], idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/stock-transfers/${id}/dispatch`, { lines }, idempotencyKey);
  }

  receive(id: string, lines: TransferLineQuantityInput[], idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/stock-transfers/${id}/receive`, { lines }, idempotencyKey);
  }

  resolveDiscrepancy(
    id: string,
    lineId: string,
    resolution: TransferDiscrepancyResolution,
    note: string | null,
    idempotencyKey: string,
  ): Observable<void> {
    return this.apiClient.post<void>(
      `/inventory/stock-transfers/${id}/lines/${lineId}/resolve-discrepancy`,
      { resolution, note },
      idempotencyKey,
    );
  }

  close(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/stock-transfers/${id}/close`, {}, idempotencyKey);
  }
}
