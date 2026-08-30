import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CaptureInvoiceReferenceRequest,
  MatchingWorklistItem,
  ThreeWayMatch,
} from './invoice-matching.models';

@Injectable({ providedIn: 'root' })
export class InvoiceMatchingService {
  private readonly apiClient = inject(ApiClient);

  worklist(varianceOnly = false): Observable<MatchingWorklistItem[]> {
    return this.apiClient.get<MatchingWorklistItem[]>('/inventory/invoice-matching/worklist', { varianceOnly });
  }

  getMatch(purchaseOrderId: string): Observable<ThreeWayMatch> {
    return this.apiClient.get<ThreeWayMatch>(`/inventory/invoice-matching/${purchaseOrderId}`);
  }

  captureInvoice(request: CaptureInvoiceReferenceRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/invoice-matching', request, idempotencyKey);
  }
}
