import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AnaesthesiaRecord,
  BookSurgeryCaseRequest,
  LogAnaesthesiaEventRequest,
  RecordIntraOperativeRequest,
  RecordPostOperativeRequest,
  RecordPreOperativeRequest,
  StartAnaesthesiaAssessmentRequest,
  SurgeryCase,
  TheatreListItem,
} from './surgery.models';

@Injectable({ providedIn: 'root' })
export class SurgeryService {
  private readonly apiClient = inject(ApiClient);

  getTheatreList(): Observable<TheatreListItem[]> {
    return this.apiClient.get<TheatreListItem[]>('/emr/surgery/theatre-list');
  }

  listForPatient(patientId: string): Observable<SurgeryCase[]> {
    return this.apiClient.get<SurgeryCase[]>(`/emr/surgery/patient/${patientId}`);
  }

  getById(id: string): Observable<SurgeryCase> {
    return this.apiClient.get<SurgeryCase>(`/emr/surgery/${id}`);
  }

  book(request: BookSurgeryCaseRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/surgery', request, crypto.randomUUID());
  }

  recordPreOperative(id: string, request: RecordPreOperativeRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/${id}/pre-operative`, request);
  }

  start(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/${id}/start`, {});
  }

  recordIntraOperative(id: string, request: RecordIntraOperativeRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/${id}/intra-operative`, request);
  }

  moveToRecovery(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/${id}/recovery`, {});
  }

  recordPostOperative(id: string, request: RecordPostOperativeRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/${id}/post-operative`, request);
  }

  signReport(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/${id}/sign-report`, {});
  }

  cancel(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/${id}/cancel`, { reason });
  }

  /** Null when the case has no anaesthetic record yet -- the API answers 200 with no body, not 404. */
  getAnaesthesia(caseId: string): Observable<AnaesthesiaRecord | null> {
    return this.apiClient.get<AnaesthesiaRecord | null>(`/emr/surgery/${caseId}/anaesthesia`);
  }

  startAnaesthesiaAssessment(caseId: string, request: StartAnaesthesiaAssessmentRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/emr/surgery/${caseId}/anaesthesia`, request, crypto.randomUUID());
  }

  updateAnaesthesiaAssessment(recordId: string, request: StartAnaesthesiaAssessmentRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/anaesthesia/${recordId}`, {
      anaesthesiaRecordId: recordId,
      ...request,
    });
  }

  beginAnaesthesia(recordId: string, monitoringUsed: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/anaesthesia/${recordId}/begin`, { monitoringUsed });
  }

  logAnaesthesiaEvent(recordId: string, request: LogAnaesthesiaEventRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/emr/surgery/anaesthesia/${recordId}/events`, request, crypto.randomUUID());
  }

  completeAnaesthesia(
    recordId: string,
    recoveryNotes: string | null,
    aldreteScore: number | null,
    postAnaestheticInstructions: string | null,
  ): Observable<void> {
    return this.apiClient.put<void>(`/emr/surgery/anaesthesia/${recordId}/complete`, {
      recoveryNotes,
      aldreteScore,
      postAnaestheticInstructions,
    });
  }
}
