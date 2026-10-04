import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  DoseCalculation,
  ParameterPolicy,
  RecordDoseCalculationRequest,
  SaveParameterPolicyRequest,
} from './dose-safety.models';

/**
 * Dose safety (spec §20; HIS-088): how old a patient parameter may be here per risk class, and the
 * calculations kept against an order.
 */
@Injectable({ providedIn: 'root' })
export class DoseSafetyService {
  private readonly apiClient = inject(ApiClient);

  parameterPolicies(facilityId: string | null = null): Observable<ParameterPolicy[]> {
    return this.apiClient.get<ParameterPolicy[]>('/pharmacy/dose-safety/parameter-policies', {
      facilityId: facilityId ?? undefined,
    });
  }

  saveParameterPolicy(request: SaveParameterPolicyRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/dose-safety/parameter-policies', request);
  }

  calculations(pharmacyOrderId: string): Observable<DoseCalculation[]> {
    return this.apiClient.get<DoseCalculation[]>(`/pharmacy/dose-safety/orders/${pharmacyOrderId}/calculations`);
  }

  record(request: RecordDoseCalculationRequest): Observable<DoseCalculation> {
    return this.apiClient.post<DoseCalculation>('/pharmacy/dose-safety/calculations', request);
  }
}
