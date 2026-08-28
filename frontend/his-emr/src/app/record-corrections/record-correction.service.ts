import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export type RecordCorrectionStatus = 'Requested' | 'Approved' | 'Rejected' | 'Withdrawn';

export interface RecordCorrectionRequest {
  id: string;
  patientId: string;
  patientFirstName: string | null;
  patientLastName: string | null;
  mrn: string | null;
  targetEntityType: string;
  targetEntityId: string;
  targetDescription: string;
  whatIsWrong: string;
  proposedCorrection: string;
  reasonItemId: string | null;
  reason: string | null;
  status: RecordCorrectionStatus;
  requestedBy: string;
  requestedByName: string | null;
  requestedAt: string;
  reviewedBy: string | null;
  reviewedByName: string | null;
  reviewedAt: string | null;
  reviewDecisionNotes: string | null;
}

export interface RaiseRecordCorrectionRequest {
  patientId: string;
  targetEntityType: string;
  targetEntityId: string;
  targetDescription: string;
  whatIsWrong: string;
  proposedCorrection: string;
  reasonItemId: string | null;
  reason: string | null;
}

/** One entry in the trail of who opened this chart. */
export interface PatientAccessLogEntry {
  id: string;
  occurredAt: string;
  eventType: string;
  actorUserId: string | null;
  actorUsername: string | null;
  actorName: string | null;
  result: string;
  ipAddress: string | null;
  entityType: string | null;
  entityId: string | null;
  isSensitive: boolean;
  metadata: string | null;
}

@Injectable({ providedIn: 'root' })
export class RecordCorrectionService {
  private readonly apiClient = inject(ApiClient);

  getWorklist(): Observable<RecordCorrectionRequest[]> {
    return this.apiClient.get<RecordCorrectionRequest[]>('/emr/record-corrections/worklist');
  }

  listForPatient(patientId: string): Observable<RecordCorrectionRequest[]> {
    return this.apiClient.get<RecordCorrectionRequest[]>(`/emr/record-corrections/patient/${patientId}`);
  }

  raise(request: RaiseRecordCorrectionRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/record-corrections', request, crypto.randomUUID());
  }

  review(id: string, approve: boolean, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/record-corrections/${id}/review`, { approve, notes });
  }

  withdraw(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/record-corrections/${id}/withdraw`, {});
  }

  getAccessLog(patientId: string, limit = 200): Observable<PatientAccessLogEntry[]> {
    return this.apiClient.get<PatientAccessLogEntry[]>(`/emr/access-log/patient/${patientId}`, { limit });
  }
}
