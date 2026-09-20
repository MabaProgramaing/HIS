import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateItemRequest,
  CreateItemUnitConversionRequest,
  Item,
  ItemCategory,
  ItemTag,
  ItemUnitConversion,
  UnitOfMeasure,
  UpdateItemRequest,
  StockLot,
  StockSerial,
  Item360,
} from './item.models';

@Injectable({ providedIn: 'root' })
export class ItemService {
  private readonly apiClient = inject(ApiClient);

  list(
    search: string | null,
    afterId: string | null,
    pageSize = 20,
    tagIds: readonly string[] | null = null,
  ): Observable<PaginatedResponse<Item>> {
    return this.apiClient.get<PaginatedResponse<Item>>('/inventory/items', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      pageSize,
      tagIds: tagIds && tagIds.length > 0 ? tagIds : undefined,
    });
  }

  /** Everything about one item on one read (HIS-064). */
  get360(id: string, movementLimit = 50, expiringWithinDays = 90): Observable<Item360> {
    return this.apiClient.get<Item360>(`/inventory/items/${id}/360`, { movementLimit, expiringWithinDays });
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

  listTags(includeInactive = false, search: string | null = null): Observable<ItemTag[]> {
    return this.apiClient.get<ItemTag[]>('/inventory/item-tags', {
      includeInactive,
      search: search ?? undefined,
    });
  }

  createTag(
    request: { name: string; arabicName: string | null },
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/item-tags', request, idempotencyKey);
  }

  updateTag(id: string, request: { name: string; arabicName: string | null }): Observable<void> {
    return this.apiClient.put<void>(`/inventory/item-tags/${id}`, { id, ...request });
  }

  setTagActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/item-tags/${id}/active`, { isActive });
  }

  addItemTag(itemId: string, tagId: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/inventory/items/${itemId}/tags/${tagId}`, {}, idempotencyKey);
  }

  removeItemTag(itemId: string, tagId: string): Observable<void> {
    return this.apiClient.delete<void>(`/inventory/items/${itemId}/tags/${tagId}`);
  }

  /** The item's lots on hand; includeEmpty adds exhausted ones, which a tag can still legitimately be on. */
  listStockLots(itemId: string, includeEmpty = false): Observable<StockLot[]> {
    return this.apiClient.get<StockLot[]>(`/inventory/items/${itemId}/stock-lots`, { includeEmpty });
  }

  listStockSerials(itemId: string): Observable<StockSerial[]> {
    return this.apiClient.get<StockSerial[]>(`/inventory/items/${itemId}/stock-serials`);
  }

  listUnitConversions(itemId: string, includeInactive = false): Observable<ItemUnitConversion[]> {
    return this.apiClient.get<ItemUnitConversion[]>(`/inventory/items/${itemId}/unit-conversions`, {
      includeInactive,
    });
  }

  createUnitConversion(
    itemId: string,
    request: CreateItemUnitConversionRequest,
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/inventory/items/${itemId}/unit-conversions`, request, idempotencyKey);
  }

  deleteUnitConversion(itemId: string, conversionId: string): Observable<void> {
    return this.apiClient.delete<void>(`/inventory/items/${itemId}/unit-conversions/${conversionId}`);
  }
}
