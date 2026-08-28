import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AddOrderFavouriteRequest,
  AddOrderSetItemRequest,
  ClinicianOrderFavourite,
  CreateOrderSetDraftRequest,
  OrderSet,
} from './order-set.models';

@Injectable({ providedIn: 'root' })
export class OrderSetService {
  private readonly apiClient = inject(ApiClient);

  list(includeUnpublished = false): Observable<OrderSet[]> {
    return this.apiClient.get<OrderSet[]>('/emr/order-sets', { includeUnpublished });
  }

  getById(id: string): Observable<OrderSet> {
    return this.apiClient.get<OrderSet>(`/emr/order-sets/${id}`);
  }

  createDraft(request: CreateOrderSetDraftRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/order-sets', request, crypto.randomUUID());
  }

  updateDraft(id: string, request: CreateOrderSetDraftRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/order-sets/${id}`, { id, ...request });
  }

  addItem(id: string, request: AddOrderSetItemRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/emr/order-sets/${id}/items`, request, crypto.randomUUID());
  }

  removeItem(id: string, itemId: string): Observable<void> {
    return this.apiClient.delete<void>(`/emr/order-sets/${id}/items/${itemId}`);
  }

  publish(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/order-sets/${id}/publish`, {});
  }

  retire(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/order-sets/${id}/retire`, {});
  }

  /** Copies a published set into a fresh draft at the next version, leaving the published one untouched. */
  revise(id: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/emr/order-sets/${id}/revise`, {}, crypto.randomUUID());
  }

  listFavourites(): Observable<ClinicianOrderFavourite[]> {
    return this.apiClient.get<ClinicianOrderFavourite[]>('/emr/order-sets/favourites');
  }

  addFavourite(request: AddOrderFavouriteRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/order-sets/favourites', request, crypto.randomUUID());
  }

  removeFavourite(id: string): Observable<void> {
    return this.apiClient.delete<void>(`/emr/order-sets/favourites/${id}`);
  }
}
