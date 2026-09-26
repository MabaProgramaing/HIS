import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AddPriceListLineRequest, CreatePriceListRequest, PriceList, PriceListLine, ResolvedItemPrice } from './price-list.models';

@Injectable({ providedIn: 'root' })
export class PriceListService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<PriceList[]> {
    return this.apiClient.get<PriceList[]>('/billing/price-lists', { includeInactive });
  }

  create(request: CreatePriceListRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/price-lists', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/price-lists/${id}/active`, { isActive });
  }

  listLines(priceListId: string): Observable<PriceListLine[]> {
    return this.apiClient.get<PriceListLine[]>(`/billing/price-lists/${priceListId}/lines`);
  }

  addLine(priceListId: string, request: AddPriceListLineRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/price-lists/${priceListId}/lines`, request, idempotencyKey);
  }

  resolvePrice(priceListId: string, itemId: string, quantity: number, asOfDate: string): Observable<ResolvedItemPrice> {
    return this.apiClient.get<ResolvedItemPrice>(`/billing/price-lists/${priceListId}/resolve-price`, { itemId, quantity, asOfDate });
  }
}
