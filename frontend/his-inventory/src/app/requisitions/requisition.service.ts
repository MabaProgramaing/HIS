import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateRequisitionRequest,
  PurchaseRequisition,
  PurchaseRequisitionPriority,
  PurchaseRequisitionSummary,
  RequisitionDecision,
} from './requisition.models';

@Injectable({ providedIn: 'root' })
export class RequisitionService {
  private readonly apiClient = inject(ApiClient);

  list(
    status: string | null = null,
    departmentWarehouseId: string | null = null,
    mineOnly = false,
  ): Observable<PurchaseRequisitionSummary[]> {
    return this.apiClient.get<PurchaseRequisitionSummary[]>('/inventory/requisitions', {
      status: status ?? undefined,
      departmentWarehouseId: departmentWarehouseId ?? undefined,
      mineOnly: mineOnly ? true : undefined,
    });
  }

  getById(id: string): Observable<PurchaseRequisition> {
    return this.apiClient.get<PurchaseRequisition>(`/inventory/requisitions/${id}`);
  }

  create(request: CreateRequisitionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/requisitions', request, idempotencyKey);
  }

  updateDraft(
    id: string,
    request: { departmentWarehouseId: string; businessPurpose: string | null; priority: PurchaseRequisitionPriority },
  ): Observable<void> {
    return this.apiClient.put<void>(`/inventory/requisitions/${id}`, { id, ...request });
  }

  submit(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/requisitions/${id}/submit`, {});
  }

  decision(id: string, decision: RequisitionDecision, note: string | null): Observable<void> {
    return this.apiClient.post<void>(`/inventory/requisitions/${id}/decision`, { id, decision, note });
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/requisitions/${id}/cancel`, {});
  }

  cancelLine(id: string, lineId: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/requisitions/${id}/lines/${lineId}/cancel`, {});
  }

  reduceLine(id: string, lineId: string, newQuantity: number): Observable<void> {
    return this.apiClient.post<void>(`/inventory/requisitions/${id}/lines/${lineId}/reduce`, { newQuantity });
  }
}
