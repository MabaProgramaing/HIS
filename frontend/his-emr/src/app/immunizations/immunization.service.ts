import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export interface Immunization {
  id: string;
  patientId: string;
  vaccineItemId: string | null;
  vaccineName: string;
  doseNumber: number | null;
  dose: string | null;
  doseValue: number | null;
  doseUnitItemId: string | null;
  siteItemId: string | null;
  routeItemId: string | null;
  route: string | null;
  site: string | null;
  administeredAt: string;
  manufacturer: string | null;
  batchNumber: string | null;
  providerId: string;
  nextDoseDueOn: string | null;
  notes: string | null;
}

@Injectable({ providedIn: 'root' })
export class ImmunizationService {
  private readonly apiClient = inject(ApiClient);

  record(request: {
    patientId: string;
    vaccineName: string | null;
    administeredAt: string;
    vaccineItemId?: string | null;
    doseNumber?: number | null;
    dose?: string | null;
    doseValue?: number | null;
    doseUnitItemId?: string | null;
    siteItemId?: string | null;
    routeItemId?: string | null;
    route?: string | null;
    site?: string | null;
    manufacturer?: string | null;
    batchNumber?: string | null;
    nextDoseDueOn?: string | null;
    notes?: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/immunizations', request, crypto.randomUUID());
  }

  listForPatient(patientId: string): Observable<Immunization[]> {
    return this.apiClient.get<Immunization[]>(`/emr/immunizations/patient/${patientId}`);
  }
}
