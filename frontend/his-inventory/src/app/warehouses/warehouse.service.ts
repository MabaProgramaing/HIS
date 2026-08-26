import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateWarehouseLocationRequest,
  CreateWarehouseRequest,
  UpdateWarehouseLocationRequest,
  UpdateWarehouseRequest,
  Warehouse,
  WarehouseLocation,
} from './warehouse.models';

@Injectable({ providedIn: 'root' })
export class WarehouseService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false, search: string | null = null): Observable<Warehouse[]> {
    return this.apiClient.get<Warehouse[]>('/inventory/warehouses', {
      includeInactive,
      search: search ?? undefined,
    });
  }

  create(request: CreateWarehouseRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/warehouses', request, idempotencyKey);
  }

  update(id: string, request: UpdateWarehouseRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/warehouses/${id}`, { id, ...request });
  }

  listLocations(warehouseId: string, includeInactive = false, search: string | null = null): Observable<WarehouseLocation[]> {
    return this.apiClient.get<WarehouseLocation[]>(`/inventory/warehouses/${warehouseId}/locations`, {
      includeInactive,
      search: search ?? undefined,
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

  updateLocation(warehouseId: string, locationId: string, request: UpdateWarehouseLocationRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/warehouses/${warehouseId}/locations/${locationId}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/warehouses/${id}/active`, { isActive });
  }

  updateManager(id: string, managerName: string | null, managerContact: string | null): Observable<void> {
    return this.apiClient.put<void>(`/inventory/warehouses/${id}/manager`, { managerName, managerContact });
  }

  setLocationActive(warehouseId: string, locationId: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/warehouses/${warehouseId}/locations/${locationId}/active`, {
      isActive,
    });
  }
}
