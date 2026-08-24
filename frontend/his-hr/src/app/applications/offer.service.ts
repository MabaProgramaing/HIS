import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateOfferRequest, Offer, ReviseOfferRequest } from './offer.models';

@Injectable({ providedIn: 'root' })
export class OfferService {
  private readonly apiClient = inject(ApiClient);

  listByApplication(applicationId: string): Observable<Offer[]> {
    return this.apiClient.get<Offer[]>('/hr/offers', { applicationId });
  }

  getById(id: string): Observable<Offer> {
    return this.apiClient.get<Offer>(`/hr/offers/${id}`);
  }

  create(request: CreateOfferRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/offers', request, idempotencyKey);
  }

  revise(request: ReviseOfferRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/offers/${request.offerId}/revise`, request, idempotencyKey);
  }

  submit(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offers/${id}/submit`, {});
  }

  approve(id: string, approvedByEmployeeId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offers/${id}/approve`, { approvedByEmployeeId });
  }

  send(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offers/${id}/send`, {});
  }

  accept(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/offers/${id}/accept`, {});
  }

  decline(id: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/offers/${id}/decline`, { reason });
  }

  withdraw(id: string, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/offers/${id}/withdraw`, { reason });
  }
}
