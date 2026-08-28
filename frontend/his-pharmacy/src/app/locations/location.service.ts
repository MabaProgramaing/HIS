import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { PharmacyLocation, PharmacyServiceType, SavePharmacyLocationRequest } from './location.models';

export interface PharmacyWarehouse {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
}

@Injectable({ providedIn: 'root' })
export class LocationService {
  private readonly apiClient = inject(ApiClient);

  list(
    options: { search?: string | null; serviceType?: PharmacyServiceType; isActive?: boolean } = {},
  ): Observable<PharmacyLocation[]> {
    return this.apiClient.get<PharmacyLocation[]>('/pharmacy/locations', {
      search: options.search ?? undefined,
      serviceType: options.serviceType ?? undefined,
      isActive: options.isActive ?? undefined,
    });
  }

  create(request: SavePharmacyLocationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/locations', request, idempotencyKey);
  }

  update(id: string, request: SavePharmacyLocationRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>(`/pharmacy/locations/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/locations/${id}/active`, { isActive });
  }

  searchWarehouses(search: string | null): Observable<PharmacyWarehouse[]> {
    return this.apiClient.get<PharmacyWarehouse[]>('/pharmacy/locations/warehouses', {
      search: search ?? undefined,
      limit: 20,
    });
  }
}
