import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export type MedicationAdministrationStatus =
  'Scheduled' | 'Given' | 'NotGiven' | 'Held' | 'Refused' | 'Missed' | 'Delayed';

export interface MedicationAdministration {
  id: string;
  patientId: string;
  medicationOrderId: string;
  medicationName: string;
  dose: string | null;
  route: string | null;
  scheduledAt: string;
  administeredAt: string | null;
  administeredBy: string | null;
  status: MedicationAdministrationStatus;
  notGivenReasonItemId: string | null;
  notGivenReason: string | null;
  notes: string | null;
}

export const NOT_GIVEN_STATUS_OPTIONS: MedicationAdministrationStatus[] = [
  'NotGiven', 'Held', 'Refused', 'Missed', 'Delayed',
];

@Injectable({ providedIn: 'root' })
export class MedicationAdministrationService {
  private readonly apiClient = inject(ApiClient);

  schedule(medicationOrderId: string, scheduledAt: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/mar', { medicationOrderId, scheduledAt }, crypto.randomUUID());
  }

  recordGiven(id: string, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/mar/${id}/given`, { notes });
  }

  recordNotGiven(
    id: string, status: MedicationAdministrationStatus, reason: string | null, reasonItemId: string | null, notes: string | null,
  ): Observable<void> {
    return this.apiClient.put<void>(`/emr/mar/${id}/not-given`, { status, reason, reasonItemId, notes });
  }

  listForPatient(patientId: string, status?: MedicationAdministrationStatus): Observable<MedicationAdministration[]> {
    return this.apiClient.get<MedicationAdministration[]>(`/emr/mar/patient/${patientId}`, { status });
  }
}
