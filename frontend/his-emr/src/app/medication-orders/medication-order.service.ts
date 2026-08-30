import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  MedicationOrder,
  MedicationOrderPharmacyStatus,
  MedicationOrderStatus,
  PrescribeMedicationRequest,
} from './medication-order.models';

export interface PreflightFinding {
  type: string;
  severity: 'Informational' | 'Warning' | 'Critical';
  message: string;
  recommendation: string;
}

export interface FormularyVerdict {
  status: 'Formulary' | 'Restricted' | 'NonFormulary' | 'TemporarilyUnavailable' | 'Retired';
  requiresApproval: boolean;
  restrictions: { restrictionType: string; detail: string | null }[];
}

/** Everything the system can say about a prescription before it is signed. */
export interface PrescribingPreflight {
  findings: PreflightFinding[];
  formulary: FormularyVerdict | null;
  shortage: { severity: string; expectedResolutionDate: string | null; guidance: string | null } | null;
  alternatives: { name: string; alternativeType: string; requiresPrescriberApproval: boolean; notes: string | null }[];
  resolvesToPharmacyConcept: boolean;
}

@Injectable({ providedIn: 'root' })
export class MedicationOrderService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, afterId: string | null, pageSize = 20, status?: MedicationOrderStatus): Observable<PaginatedResponse<MedicationOrder>> {
    return this.apiClient.get<PaginatedResponse<MedicationOrder>>(`/emr/medications/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
      status,
    });
  }

  pharmacyStatus(patientId: string): Observable<MedicationOrderPharmacyStatus[]> {
    return this.apiClient.get<MedicationOrderPharmacyStatus[]>(
      `/emr/medications/patient/${patientId}/pharmacy-status`,
    );
  }

  preflight(request: {
    patientId: string;
    medicationDefinitionId: string | null;
    medicationName: string;
    doseValue: number | null;
    doseUnitItemId: string | null;
    route: string | null;
  }): Observable<PrescribingPreflight> {
    return this.apiClient.get<PrescribingPreflight>('/emr/medications/prescribing-preflight', {
      patientId: request.patientId,
      medicationDefinitionId: request.medicationDefinitionId ?? undefined,
      medicationName: request.medicationName,
      doseValue: request.doseValue ?? undefined,
      doseUnitItemId: request.doseUnitItemId ?? undefined,
      route: request.route ?? undefined,
    });
  }

  prescribe(request: PrescribeMedicationRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/medications', request, crypto.randomUUID());
  }

  advanceStatus(id: string, targetStatus: MedicationOrderStatus): Observable<void> {
    return this.apiClient.put<void>(`/emr/medications/${id}/status`, { targetStatus });
  }

  discontinue(id: string, reason: string, reasonItemId: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/medications/${id}/discontinue`, { reason, reasonItemId });
  }
}
