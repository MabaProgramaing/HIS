import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddConsignmentLineRequest,
  ConsignmentAgreement,
  ConsignmentAgreementLine,
  ConsignmentAgreementStatus,
  ConsignmentConsumption,
  ConsignmentModel,
  ConsignmentReplenishment,
  ConsumedConsignmentStatus,
  CreateConsignmentAgreementRequest,
} from './consignment.models';

export interface ConsignmentListFilters {
  status?: ConsignmentAgreementStatus | null;
  model?: ConsignmentModel | null;
  supplierId?: string | null;
  warehouseId?: string | null;
}

@Injectable({ providedIn: 'root' })
export class ConsignmentService {
  private readonly apiClient = inject(ApiClient);

  listAgreements(
    search: string | null,
    afterId: string | null,
    filters: ConsignmentListFilters = {},
  ): Observable<PaginatedResponse<ConsignmentAgreement>> {
    return this.apiClient.get<PaginatedResponse<ConsignmentAgreement>>('/inventory/consignment/agreements', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      status: filters.status ?? undefined,
      model: filters.model ?? undefined,
      supplierId: filters.supplierId ?? undefined,
      warehouseId: filters.warehouseId ?? undefined,
    });
  }

  getAgreement(id: string): Observable<ConsignmentAgreement> {
    return this.apiClient.get<ConsignmentAgreement>(`/inventory/consignment/agreements/${id}`);
  }

  /** The agreement's items with what is actually on the shelf against each. */
  getAgreementLines(id: string): Observable<ConsignmentAgreementLine[]> {
    return this.apiClient.get<ConsignmentAgreementLine[]>(`/inventory/consignment/agreements/${id}/lines`);
  }

  createAgreement(request: CreateConsignmentAgreementRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/consignment/agreements', request, idempotencyKey);
  }

  addLine(id: string, request: AddConsignmentLineRequest, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/consignment/agreements/${id}/lines`, request, idempotencyKey);
  }

  removeLine(id: string, lineId: string): Observable<void> {
    return this.apiClient.delete<void>(`/inventory/consignment/agreements/${id}/lines/${lineId}`);
  }

  activate(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/consignment/agreements/${id}/activate`, {}, idempotencyKey);
  }

  suspend(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/consignment/agreements/${id}/suspend`, {}, idempotencyKey);
  }

  terminate(id: string, reason: string | null, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/consignment/agreements/${id}/terminate`, { reason }, idempotencyKey);
  }

  listConsumptions(
    afterId: string | null,
    agreementId: string | null,
    status: ConsumedConsignmentStatus | null,
  ): Observable<PaginatedResponse<ConsignmentConsumption>> {
    return this.apiClient.get<PaginatedResponse<ConsignmentConsumption>>('/inventory/consignment/consumptions', {
      afterId: afterId ?? undefined,
      agreementId: agreementId ?? undefined,
      status: status ?? undefined,
    });
  }

  invoiceConsumption(id: string, supplierInvoiceReference: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/inventory/consignment/consumptions/${id}/invoice`,
      { supplierInvoiceReference },
      idempotencyKey,
    );
  }

  settleConsumption(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/consignment/consumptions/${id}/settle`, {}, idempotencyKey);
  }

  disputeConsumption(id: string, reason: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/consignment/consumptions/${id}/dispute`, { reason }, idempotencyKey);
  }

  /** Advisory only: under VMI the supplier decides and delivers. */
  getReplenishment(agreementId: string | null): Observable<ConsignmentReplenishment[]> {
    return this.apiClient.get<ConsignmentReplenishment[]>('/inventory/consignment/replenishment', {
      agreementId: agreementId ?? undefined,
    });
  }
}
