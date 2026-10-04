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
  /** Where the order sits in the pharmacy pipeline; null when pharmacy has no record of it. */
  pharmacyStatus: string | null;
  dispensedQuantity: number | null;
  /** Whether the medication has physically left the pharmacy — the go/no-go signal for this dose. */
  isDispensed: boolean;
  notes: string | null;
  /** The recorded entry this one supersedes; null for an original entry. */
  correctsAdministrationId: string | null;
}

export const NOT_GIVEN_STATUS_OPTIONS: MedicationAdministrationStatus[] = [
  'NotGiven', 'Held', 'Refused', 'Missed', 'Delayed',
];

/** A scheduled dose that is due or already late, on the nursing round worklist (spec §34). */
export interface DueMedicationWorklistItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  medicationName: string;
  dose: string | null;
  route: string | null;
  scheduledAt: string;
  isOverdue: boolean;
  wardName: string | null;
  roomCode: string | null;
  bedCode: string | null;
}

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

  /** Supersedes a recorded entry with a new Scheduled one; the original stays in the record unchanged. */
  correct(id: string): Observable<string> {
    return this.apiClient.post<string>(`/emr/mar/${id}/corrections`, {});
  }

  getDueWorklist(lookaheadMinutes = 60): Observable<DueMedicationWorklistItem[]> {
    return this.apiClient.get<DueMedicationWorklistItem[]>('/emr/mar/due-worklist', { lookaheadMinutes });
  }

  listForPatient(patientId: string, status?: MedicationAdministrationStatus): Observable<MedicationAdministration[]> {
    return this.apiClient.get<MedicationAdministration[]>(`/emr/mar/patient/${patientId}`, { status });
  }
}
