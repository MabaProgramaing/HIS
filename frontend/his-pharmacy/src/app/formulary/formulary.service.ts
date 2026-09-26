import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { FormularyStatus } from '../medications/medication.models';
import {
  CommitteeDecisionRequest,
  FormularyCommitteeMeeting,
  FormularyEntry,
  MedicationAlternative,
  RecordFormularyDecisionRequest,
  SaveMedicationAlternativeRequest,
} from './formulary.models';

@Injectable({ providedIn: 'root' })
export class FormularyService {
  private readonly apiClient = inject(ApiClient);

  list(
    options: { search?: string | null; status?: FormularyStatus; requiresApproval?: boolean; asOf?: string } = {},
  ): Observable<FormularyEntry[]> {
    return this.apiClient.get<FormularyEntry[]>('/pharmacy/formulary', {
      search: options.search ?? undefined,
      status: options.status ?? undefined,
      requiresApproval: options.requiresApproval ?? undefined,
      asOf: options.asOf ?? undefined,
      limit: 200,
    });
  }

  history(medicationConceptId: string): Observable<FormularyEntry[]> {
    return this.apiClient.get<FormularyEntry[]>(`/pharmacy/formulary/medication/${medicationConceptId}`);
  }

  recordDecision(request: RecordFormularyDecisionRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/formulary/decisions', request, idempotencyKey);
  }

  amend(
    id: string,
    request: { reviewDate: string | null; decisionReference: string | null; rationaleNotes: string | null },
  ): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/formulary/decisions/${id}`, request);
  }

  /** The committee's meetings, each with the agenda built from open formulary requests (HIS-117). */
  committeeMeetings(options: { committeeId?: string | null; scheduledOnly?: boolean } = {}): Observable<FormularyCommitteeMeeting[]> {
    return this.apiClient.get<FormularyCommitteeMeeting[]>('/pharmacy/formulary/committee/meetings', {
      committeeId: options.committeeId ?? undefined,
      scheduledOnly: options.scheduledOnly ?? undefined,
    });
  }

  /** Tables every open formulary request. Returns how many were added; running it again adds only what is new. */
  buildAgenda(meetingId: string): Observable<number> {
    return this.apiClient.post<number>(`/pharmacy/formulary/committee/meetings/${meetingId}/agenda`, {});
  }

  /** Records the decision and writes the formulary entry in one act. */
  decideAgendaItem(agendaItemId: string, request: CommitteeDecisionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(
      `/pharmacy/formulary/committee/agenda-items/${agendaItemId}/decision`,
      request,
    );
  }

  setAgendaItemStatus(agendaItemId: string, withdraw: boolean, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/formulary/committee/agenda-items/${agendaItemId}/status`, {
      withdraw,
      notes,
    });
  }

  listAlternatives(medicationConceptId: string, includeInactive = false): Observable<MedicationAlternative[]> {
    return this.apiClient.get<MedicationAlternative[]>(`/pharmacy/alternatives/medication/${medicationConceptId}`, {
      includeInactive,
    });
  }

  createAlternative(request: SaveMedicationAlternativeRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/alternatives', request, idempotencyKey);
  }

  setAlternativeActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/pharmacy/alternatives/${id}/active`, { isActive });
  }
}
