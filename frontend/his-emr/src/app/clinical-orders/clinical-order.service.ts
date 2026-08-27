import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ClinicalOrder, OrderStatus, OrderType, PlaceClinicalOrderRequest } from './clinical-order.models';

@Injectable({ providedIn: 'root' })
export class ClinicalOrderService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(
    patientId: string,
    afterId: string | null,
    pageSize = 20,
    orderType?: OrderType,
    status?: OrderStatus,
  ): Observable<PaginatedResponse<ClinicalOrder>> {
    return this.apiClient.get<PaginatedResponse<ClinicalOrder>>(`/emr/orders/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
      orderType,
      status,
    });
  }

  place(request: PlaceClinicalOrderRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/orders', request, crypto.randomUUID());
  }

  advanceStatus(id: string, targetStatus: OrderStatus): Observable<void> {
    return this.apiClient.put<void>(`/emr/orders/${id}/status`, { targetStatus });
  }

  cancel(id: string, reason: string, reasonItemId: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/orders/${id}/cancel`, { reason, reasonItemId });
  }

  discontinue(id: string, reason: string, reasonItemId: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/orders/${id}/discontinue`, { reason, reasonItemId });
  }
}
