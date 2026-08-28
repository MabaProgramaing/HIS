import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CompoundedPreparation,
  CompoundingFormula,
  CompoundingOrder,
  CompoundingOrderStatus,
  CompoundingType,
  CreateCompoundingOrderRequest,
  PreparationStatus,
  RecordPreparationRequest,
  SaveFormulaRequest,
  SaveFormulaVersionRequest,
} from './compounding.models';

@Injectable({ providedIn: 'root' })
export class CompoundingService {
  private readonly apiClient = inject(ApiClient);

  formulas(
    options: { search?: string | null; compoundingType?: CompoundingType; isActive?: boolean } = {},
  ): Observable<CompoundingFormula[]> {
    return this.apiClient.get<CompoundingFormula[]>('/pharmacy/compounding/formulas', {
      search: options.search ?? undefined,
      compoundingType: options.compoundingType ?? undefined,
      isActive: options.isActive ?? undefined,
      limit: 200,
    });
  }

  formula(id: string): Observable<CompoundingFormula> {
    return this.apiClient.get<CompoundingFormula>(`/pharmacy/compounding/formulas/${id}`);
  }

  saveFormula(request: SaveFormulaRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/compounding/formulas', request, idempotencyKey);
  }

  saveVersion(request: SaveFormulaVersionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/compounding/formulas/versions', request, idempotencyKey);
  }

  publishVersion(versionId: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/compounding/formulas/versions/${versionId}/publish`, {}, idempotencyKey);
  }

  retireVersion(versionId: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/compounding/formulas/versions/${versionId}/retire`, {}, idempotencyKey);
  }

  orders(
    options: { pharmacyLocationId?: string; status?: CompoundingOrderStatus; openOnly?: boolean } = {},
  ): Observable<CompoundingOrder[]> {
    return this.apiClient.get<CompoundingOrder[]>('/pharmacy/compounding/orders', {
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      status: options.status ?? undefined,
      openOnly: options.openOnly ?? false,
      limit: 200,
    });
  }

  createOrder(request: CreateCompoundingOrderRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/compounding/orders', request, idempotencyKey);
  }

  cancelOrder(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/compounding/orders/${id}/cancel`, {}, idempotencyKey);
  }

  preparations(
    options: { compoundingOrderId?: string; pharmacyLocationId?: string; status?: PreparationStatus } = {},
  ): Observable<CompoundedPreparation[]> {
    return this.apiClient.get<CompoundedPreparation[]>('/pharmacy/compounding/preparations', {
      compoundingOrderId: options.compoundingOrderId ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      status: options.status ?? undefined,
      limit: 200,
    });
  }

  recordPreparation(request: RecordPreparationRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/compounding/preparations', request, idempotencyKey);
  }

  release(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/compounding/preparations/${id}/release`, {}, idempotencyKey);
  }

  reject(id: string, reasonItemId: string, notes: string | null, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/pharmacy/compounding/preparations/${id}/reject`,
      { reasonItemId, notes },
      idempotencyKey,
    );
  }

  quarantine(id: string, reasonItemId: string, notes: string | null, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/pharmacy/compounding/preparations/${id}/quarantine`,
      { reasonItemId, notes },
      idempotencyKey,
    );
  }
}
