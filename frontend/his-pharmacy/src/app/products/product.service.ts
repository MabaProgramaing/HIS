import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { MedicationProduct, SaveMedicationProductRequest } from './product.models';

export interface PharmacyInventoryItem {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  lotTrackingRequired: boolean;
  expiryTrackingRequired: boolean;
  alreadyLinked: boolean;
}

@Injectable({ providedIn: 'root' })
export class ProductService {
  private readonly apiClient = inject(ApiClient);

  list(
    options: { medicationConceptId?: string; search?: string | null; isActive?: boolean; limit?: number } = {},
  ): Observable<MedicationProduct[]> {
    return this.apiClient.get<MedicationProduct[]>('/pharmacy/products', {
      medicationConceptId: options.medicationConceptId ?? undefined,
      search: options.search ?? undefined,
      isActive: options.isActive ?? undefined,
      limit: options.limit ?? 200,
    });
  }

  create(request: SaveMedicationProductRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/products', request, idempotencyKey);
  }

  update(id: string, request: SaveMedicationProductRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>(`/pharmacy/products/${id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/products/${id}/active`, { isActive });
  }

  searchInventoryItems(search: string | null, includeLinked = false): Observable<PharmacyInventoryItem[]> {
    return this.apiClient.get<PharmacyInventoryItem[]>('/pharmacy/products/inventory-items', {
      search: search ?? undefined,
      includeLinked,
      limit: 20,
    });
  }
}
