import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AmendClinicalNoteRequest,
  ClinicalNote,
  ClinicalNoteStatus,
  ClinicalNoteSummary,
  ClinicalNoteType,
  CreateClinicalNoteDraftRequest,
  UnsignedNoteWorklistItem,
  UpdateClinicalNoteDraftRequest,
} from './clinical-note.models';

@Injectable({ providedIn: 'root' })
export class ClinicalNoteService {
  private readonly apiClient = inject(ApiClient);

  getById(id: string): Observable<ClinicalNote> {
    return this.apiClient.get<ClinicalNote>(`/emr/clinical-notes/${id}`);
  }

  listForPatient(
    patientId: string,
    afterId: string | null,
    pageSize = 20,
    noteType?: ClinicalNoteType,
    status?: ClinicalNoteStatus,
  ): Observable<PaginatedResponse<ClinicalNoteSummary>> {
    return this.apiClient.get<PaginatedResponse<ClinicalNoteSummary>>(`/emr/clinical-notes/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
      noteType,
      status,
    });
  }

  getUnsignedWorklist(): Observable<UnsignedNoteWorklistItem[]> {
    return this.apiClient.get<UnsignedNoteWorklistItem[]>('/emr/clinical-notes/unsigned-worklist');
  }

  listForEncounter(encounterId: string): Observable<ClinicalNoteSummary[]> {
    return this.apiClient.get<ClinicalNoteSummary[]>(`/emr/clinical-notes/encounter/${encounterId}`);
  }

  createDraft(request: CreateClinicalNoteDraftRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/clinical-notes', request, crypto.randomUUID());
  }

  updateDraft(request: UpdateClinicalNoteDraftRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/clinical-notes/${request.id}/draft`, request);
  }

  complete(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/clinical-notes/${id}/complete`, {});
  }

  sign(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/clinical-notes/${id}/sign`, {});
  }

  cosign(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/clinical-notes/${id}/cosign`, {});
  }

  amend(id: string, request: AmendClinicalNoteRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/emr/clinical-notes/${id}/amendments`, request, crypto.randomUUID());
  }

  markEnteredInError(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/clinical-notes/${id}/entered-in-error`, { reason });
  }
}
