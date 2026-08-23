import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateWarehouseLocationRequest, CreateWarehouseRequest, Warehouse, WarehouseLocation } from './warehouse.models';

@Injectable({ providedIn: 'root' })
export class WarehouseService {
  private readonly apiClient = inject(ApiClient);

  list(): Observable<Warehouse[]> {
    return this.apiClient.get<Warehouse[]>('/api/v1/inventory/warehouses');
  }

  create(request: CreateWarehouseRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/api/v1/inventory/warehouses', request, idempotencyKey);
  }

  listLocations(warehouseId: string): Observable<WarehouseLocation[]> {
    return this.apiClient.get<WarehouseLocation[]>(`/api/v1/inventory/warehouses/${warehouseId}/locations`);
  }

  createLocation(
    warehouseId: string,
    request: CreateWarehouseLocationRequest,
    idempotencyKey: string,
  ): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(
      `/api/v1/inventory/warehouses/${warehouseId}/locations`,
      request,
      idempotencyKey,
    );
  }

  deactivate(id: string): Observable<void> {
    return this.apiClient.put<void>(`/api/v1/inventory/warehouses/${id}/active`, { isActive: false });
  }

  deactivateLocation(warehouseId: string, locationId: string): Observable<void> {
    return this.apiClient.put<void>(`/api/v1/inventory/warehouses/${warehouseId}/locations/${locationId}/active`, {
      isActive: false,
    });
  }
}
