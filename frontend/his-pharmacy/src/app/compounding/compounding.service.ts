import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  ChartParameters,
  CompoundedPreparation,
  CompoundingFormula,
  CompoundingOrder,
  CompoundingOrderStatus,
  CompoundingType,
  CreateCompoundingOrderRequest,
  NutritionAccessRoute,
  NutritionComponentInput,
  NutritionComponentProfile,
  NutritionOrder,
  NutritionSafety,
  PreparationCheckDimension,
  PreparationClinicalContext,
  PreparationParametersRequest,
  PreparationSafetyCheck,
  PreparationStatus,
  RecordPreparationRequest,
  SafetyCheckStatus,
  SaveFormulaRequest,
  SaveFormulaVersionRequest,
  SaveNutritionProfileRequest,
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

  order(id: string): Observable<CompoundingOrder> {
    return this.apiClient.get<CompoundingOrder>(`/pharmacy/compounding/orders/${id}`);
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

  release(
    id: string,
    confirmedChecks: PreparationCheckDimension[],
    checkNotes: string | null,
    idempotencyKey: string,
  ): Observable<void> {
    return this.apiClient.post<void>(
      `/pharmacy/compounding/preparations/${id}/release`,
      { confirmedChecks, checkNotes },
      idempotencyKey,
    );
  }

  parameters(compoundingOrderId: string): Observable<PreparationClinicalContext> {
    return this.apiClient.get<PreparationClinicalContext>(
      `/pharmacy/compounding/orders/${compoundingOrderId}/parameters`,
    );
  }

  chartParameters(patientId: string): Observable<ChartParameters> {
    return this.apiClient.get<ChartParameters>(`/pharmacy/compounding/patients/${patientId}/chart-parameters`, {
      labLimit: 10,
    });
  }

  saveParameters(compoundingOrderId: string, request: PreparationParametersRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>(
      `/pharmacy/compounding/orders/${compoundingOrderId}/parameters`,
      request,
    );
  }

  verifyParameters(compoundingOrderId: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(
      `/pharmacy/compounding/orders/${compoundingOrderId}/parameters/verify`,
      {},
      idempotencyKey,
    );
  }

  safetyChecks(compoundingOrderId: string): Observable<PreparationSafetyCheck[]> {
    return this.apiClient.get<PreparationSafetyCheck[]>(
      `/pharmacy/compounding/orders/${compoundingOrderId}/safety-checks`,
    );
  }

  answerSafetyCheck(id: string, status: SafetyCheckStatus, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/compounding/safety-checks/${id}`, { status, notes });
  }

  nutrition(compoundingOrderId: string): Observable<NutritionOrder> {
    return this.apiClient.get<NutritionOrder>(`/pharmacy/compounding/orders/${compoundingOrderId}/nutrition`);
  }

  /** What the governed hard limits make of this bag (spec §36; HIS-114). */
  nutritionSafety(compoundingOrderId: string): Observable<NutritionSafety> {
    return this.apiClient.get<NutritionSafety>(`/pharmacy/compounding/orders/${compoundingOrderId}/nutrition/safety`);
  }

  /** Which vein the bag is for. Without it neither osmolarity ceiling can be applied. */
  setNutritionAccessRoute(compoundingOrderId: string, accessRoute: NutritionAccessRoute | null): Observable<void> {
    return this.apiClient.put<void>(
      `/pharmacy/compounding/orders/${compoundingOrderId}/nutrition/access-route`,
      { accessRoute },
    );
  }

  saveNutrition(compoundingOrderId: string, components: NutritionComponentInput[]): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/compounding/orders/${compoundingOrderId}/nutrition`, { components });
  }

  nutritionProfiles(isActive: boolean | null = null): Observable<NutritionComponentProfile[]> {
    return this.apiClient.get<NutritionComponentProfile[]>('/pharmacy/compounding/nutrition-profiles', {
      isActive: isActive ?? undefined,
    });
  }

  saveNutritionProfile(request: SaveNutritionProfileRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/compounding/nutrition-profiles', request, idempotencyKey);
  }

  setNutritionProfileActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/compounding/nutrition-profiles/${id}/active`, { isActive });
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
