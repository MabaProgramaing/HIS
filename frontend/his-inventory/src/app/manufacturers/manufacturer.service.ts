import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateManufacturerRequest, Manufacturer, UpdateManufacturerRequest } from './manufacturer.models';

@Injectable({ providedIn: 'root' })
export class ManufacturerService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false, search: string | null = null): Observable<Manufacturer[]> {
    return this.apiClient.get<Manufacturer[]>('/inventory/manufacturers', {
      includeInactive,
      search: search ?? undefined,
    });
  }

  create(request: CreateManufacturerRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/inventory/manufacturers', request, idempotencyKey);
  }

  update(id: string, request: UpdateManufacturerRequest): Observable<void> {
    return this.apiClient.put<void>(`/inventory/manufacturers/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/inventory/manufacturers/${id}/active`, { isActive });
  }
}
