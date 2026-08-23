import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateWarehouseLocationRequest, CreateWarehouseRequest, Warehouse, WarehouseLocation } from './warehouse.models';

@Injectable({ providedIn: 'root' })
export class WarehouseService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Warehouse[]> {
    return this.apiClient.get<Warehouse[]>('/inventory/warehouses', { includeInactive });
  }

  create(request: CreateWarehouseRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/warehouses', request, idempotencyKey);
  }

  listLocations(warehouseId: string, includeInactive = false): Observable<WarehouseLocation[]> {
    return this.apiClient.get<WarehouseLocation[]>(`/inventory/warehouses/${warehouseId}/locations`, {
      includeInactive,
    });
  }

  createLocation(
    warehouseId: string,
    request: CreateWarehouseLocationRequest,
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(
      `/inventory/warehouses/${warehouseId}/locations`,
      request,
      idempotencyKey,
    );
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/warehouses/${id}/active`, { isActive });
  }

  setLocationActive(warehouseId: string, locationId: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/warehouses/${warehouseId}/locations/${locationId}/active`, {
      isActive,
    });
  }
}
