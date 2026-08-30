import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AwardQuotationLineInput,
  CaptureQuotationRequest,
  CreateRfqRequest,
  QuotationComparison,
  Rfq,
  RfqInvitationResponse,
  RfqSummary,
  SupplierQuotation,
} from './rfq.models';

@Injectable({ providedIn: 'root' })
export class RfqService {
  private readonly apiClient = inject(ApiClient);

  list(status: string | null = null): Observable<RfqSummary[]> {
    return this.apiClient.get<RfqSummary[]>('/inventory/rfqs', { status: status ?? undefined });
  }

  getById(id: string): Observable<Rfq> {
    return this.apiClient.get<Rfq>(`/inventory/rfqs/${id}`);
  }

  create(request: CreateRfqRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/rfqs', request, idempotencyKey);
  }

  send(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/rfqs/${id}/send`, {});
  }

  amend(id: string, responseDueDate: string | null, notes: string | null): Observable<void> {
    return this.apiClient.post<void>(`/inventory/rfqs/${id}/amend`, { id, responseDueDate, notes });
  }

  close(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/rfqs/${id}/close`, {});
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/rfqs/${id}/cancel`, {});
  }

  recordInvitationResponse(id: string, supplierId: string, response: RfqInvitationResponse): Observable<void> {
    return this.apiClient.post<void>(`/inventory/rfqs/${id}/invitations/${supplierId}/response`, { response });
  }

  listQuotations(id: string): Observable<SupplierQuotation[]> {
    return this.apiClient.get<SupplierQuotation[]>(`/inventory/rfqs/${id}/quotations`);
  }

  getComparison(id: string): Observable<QuotationComparison> {
    return this.apiClient.get<QuotationComparison>(`/inventory/rfqs/${id}/comparison`);
  }

  captureQuotation(request: CaptureQuotationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/quotations', request, idempotencyKey);
  }

  awardLines(
    quotationId: string,
    lines: AwardQuotationLineInput[],
    notAwardedReason: string | null,
    allowExpired = false,
  ): Observable<void> {
    return this.apiClient.post<void>(`/inventory/quotations/${quotationId}/award`, {
      quotationId,
      lines,
      notAwardedReason,
      allowExpired,
    });
  }
}
