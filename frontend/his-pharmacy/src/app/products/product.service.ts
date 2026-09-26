import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  MedicationProduct,
  MedicationProductUnits,
  MedicationQuantityConversion,
  MedicationSubstitutionGroup,
  SaveMedicationProductRequest,
  SaveMedicationSubstitutionGroupRequest,
} from './product.models';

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
    options: { medicationConceptId?: string; search?: string | null; isActive?: boolean; limit?: number; substitutionGroupId?: string } = {},
  ): Observable<MedicationProduct[]> {
    return this.apiClient.get<MedicationProduct[]>('/pharmacy/products', {
      medicationConceptId: options.medicationConceptId ?? undefined,
      search: options.search ?? undefined,
      isActive: options.isActive ?? undefined,
      limit: options.limit ?? 200,
      substitutionGroupId: options.substitutionGroupId ?? undefined,
    });
  }

  /** The product a medication is dispensed as by default: the facility's choice, else the enterprise default, else null. */
  preferred(medicationConceptId: string, facilityId: string | null = null): Observable<MedicationProduct | null> {
    return this.apiClient.get<MedicationProduct | null>('/pharmacy/products/preferred', {
      medicationConceptId,
      facilityId: facilityId ?? undefined,
    });
  }

  units(id: string): Observable<MedicationProductUnits> {
    return this.apiClient.get<MedicationProductUnits>(`/pharmacy/products/${id}/units`);
  }

  /** Server-side conversion -- the same arithmetic the dispense does, so the preview and the ledger agree. */
  convert(
    id: string,
    quantity: number,
    fromUnitOfMeasureId: string | null = null,
    toUnitOfMeasureId: string | null = null,
  ): Observable<MedicationQuantityConversion> {
    return this.apiClient.get<MedicationQuantityConversion>(`/pharmacy/products/${id}/convert`, {
      quantity,
      fromUnitOfMeasureId: fromUnitOfMeasureId ?? undefined,
      toUnitOfMeasureId: toUnitOfMeasureId ?? undefined,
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

  substitutionGroups(search: string | null = null, includeInactive = false): Observable<MedicationSubstitutionGroup[]> {
    return this.apiClient.get<MedicationSubstitutionGroup[]>('/pharmacy/products/substitution-groups', {
      search: search ?? undefined,
      includeInactive,
      limit: 20,
    });
  }

  createSubstitutionGroup(request: SaveMedicationSubstitutionGroupRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/products/substitution-groups', request, idempotencyKey);
  }
}
