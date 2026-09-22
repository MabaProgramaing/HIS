import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CounselingLanguage,
  CounselingPolicy,
  CounselingRequirement,
  DispenseHandover,
  DispenseLeaflet,
  LeafletSelection,
  MedicationInstructionSheet,
  PatientLeaflet,
  PickupBoard,
  PickupQueueItem,
  RecordCounselingRequest,
  RecordHandoverRequest,
  SavePatientLeafletRequest,
  SavePatientLeafletVersionRequest,
} from './pickup.models';

/**
 * The outpatient counter (spec §13, §31; HIS-084): the pickup queue, the waiting-area board, the
 * hand-over, the patient leaflet and the counselling record.
 */
@Injectable({ providedIn: 'root' })
export class PickupService {
  private readonly apiClient = inject(ApiClient);

  queue(pharmacyLocationId: string, includeCollected = false): Observable<PickupQueueItem[]> {
    return this.apiClient.get<PickupQueueItem[]>('/pharmacy/pickup/queue', { pharmacyLocationId, includeCollected });
  }

  /** The waiting-area screen. Ticket numbers and readiness only. */
  board(pharmacyLocationId: string): Observable<PickupBoard> {
    return this.apiClient.get<PickupBoard>('/pharmacy/pickup/board', { pharmacyLocationId });
  }

  issueTicket(pharmacyOrderId: string): Observable<string> {
    return this.apiClient.post<string>('/pharmacy/pickup/tickets', { pharmacyOrderId });
  }

  callTicket(pickupTicketId: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/pickup/tickets/${pickupTicketId}/call`, {});
  }

  recordHandover(request: RecordHandoverRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/pickup/handovers', request);
  }

  handover(dispenseId: string): Observable<DispenseHandover | null> {
    return this.apiClient.get<DispenseHandover | null>(`/pharmacy/pickup/handovers/${dispenseId}`);
  }

  instructions(dispenseId: string, language?: CounselingLanguage | null): Observable<MedicationInstructionSheet> {
    return this.apiClient.get<MedicationInstructionSheet>(`/pharmacy/pickup/instructions/${dispenseId}`, {
      language: language ?? undefined,
    });
  }

  counseling(dispenseId: string): Observable<CounselingRequirement> {
    return this.apiClient.get<CounselingRequirement>(`/pharmacy/pickup/counseling/${dispenseId}`);
  }

  recordCounseling(request: RecordCounselingRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/pickup/counseling', request);
  }

  counselingPolicy(facilityId: string | null = null): Observable<CounselingPolicy> {
    return this.apiClient.get<CounselingPolicy>('/pharmacy/pickup/counseling/policy', {
      facilityId: facilityId ?? undefined,
    });
  }

  /** The endpoint has existed since HIS-084; until HIS-107 nothing in the app could reach it. */
  saveCounselingPolicy(policy: Omit<CounselingPolicy, 'id' | 'source'>): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/pickup/counseling/policy', policy);
  }

  // ---- Governed patient leaflets (spec §31; HIS-119) ----------------------------------------

  leaflets(
    options: { medicationConceptId?: string | null; language?: CounselingLanguage | null; includeInactive?: boolean } = {},
  ): Observable<PatientLeaflet[]> {
    return this.apiClient.get<PatientLeaflet[]>('/pharmacy/pickup/leaflets', {
      medicationConceptId: options.medicationConceptId ?? undefined,
      language: options.language ?? undefined,
      includeInactive: options.includeInactive ?? false,
    });
  }

  /** Which leaflet to hand over, or plainly why there is none. Never 404s for "no leaflet". */
  selectLeaflet(medicationConceptId: string, language: CounselingLanguage): Observable<LeafletSelection> {
    return this.apiClient.get<LeafletSelection>('/pharmacy/pickup/leaflets/selection', {
      medicationConceptId,
      language,
    });
  }

  dispenseLeaflets(dispenseId: string, language: CounselingLanguage): Observable<DispenseLeaflet[]> {
    return this.apiClient.get<DispenseLeaflet[]>(`/pharmacy/pickup/counseling/${dispenseId}/leaflets`, { language });
  }

  saveLeaflet(request: SavePatientLeafletRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/pickup/leaflets', request);
  }

  saveLeafletVersion(request: SavePatientLeafletVersionRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/pickup/leaflets/versions', request);
  }

  publishLeafletVersion(id: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/pickup/leaflets/versions/${id}/publish`, {});
  }

  retireLeafletVersion(id: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/pickup/leaflets/versions/${id}/retire`, {});
  }
}
