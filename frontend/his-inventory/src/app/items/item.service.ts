import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateItemRequest, Item, ItemCategory, UnitOfMeasure, UpdateItemRequest } from './item.models';

@Injectable({ providedIn: 'root' })
export class ItemService {
  private readonly apiClient = inject(ApiClient);

  list(search: string | null, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<Item>> {
    return this.apiClient.get<PaginatedResponse<Item>>('/inventory/items', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  getById(id: string): Observable<Item> {
    return this.apiClient.get<Item>(`/inventory/items/${id}`);
  }

  create(request: CreateItemRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/items', request, idempotencyKey);
  }

  update(request: UpdateItemRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/items/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/items/${id}/active`, { isActive });
  }

  listCategories(includeInactive = false, search: string | null = null): Observable<ItemCategory[]> {
    return this.apiClient.get<ItemCategory[]>('/inventory/item-categories', {
      includeInactive,
      search: search ?? undefined,
    });
  }

  createCategory(
    request: { code: string; name: string; arabicName: string | null },
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/item-categories', request, idempotencyKey);
  }

  updateCategory(id: string, request: { name: string; arabicName: string | null }): Observable<void> {
    return this.apiClient.put<void>(`/inventory/item-categories/${id}`, { id, ...request });
  }

  setCategoryActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/item-categories/${id}/active`, { isActive });
  }

  listUnitsOfMeasure(includeInactive = false, search: string | null = null): Observable<UnitOfMeasure[]> {
    return this.apiClient.get<UnitOfMeasure[]>('/inventory/units-of-measure', {
      includeInactive,
      search: search ?? undefined,
    });
  }

  createUnitOfMeasure(
    request: { code: string; name: string; arabicName: string | null },
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/units-of-measure', request, idempotencyKey);
  }

  updateUnitOfMeasure(id: string, request: { name: string; arabicName: string | null }): Observable<void> {
    return this.apiClient.put<void>(`/inventory/units-of-measure/${id}`, { id, ...request });
  }

  setUnitOfMeasureActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/units-of-measure/${id}/active`, { isActive });
  }
}
