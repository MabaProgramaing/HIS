import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export type DischargeSummaryStatus = 'Draft' | 'InReview' | 'Final' | 'Amended';

export interface DischargeSummary {
  id: string;
  patientId: string;
  encounterId: string;
  admissionId: string | null;
  admissionReason: string | null;
  admissionDiagnosisText: string | null;
  finalDiagnosisId: string | null;
  finalDiagnosisText: string | null;
  relevantHistory: string | null;
  keyFindings: string | null;
  proceduresSummary: string | null;
  surgerySummary: string | null;
  laboratorySummary: string | null;
  radiologySummary: string | null;
  hospitalCourse: string | null;
  conditionAtDischarge: string | null;
  dischargeMedications: string | null;
  followUpInstructions: string | null;
  diet: string | null;
  activity: string | null;
  warningSigns: string | null;
  status: DischargeSummaryStatus;
  preparedBy: string;
  preparedAt: string;
  finalizedBy: string | null;
  finalizedAt: string | null;
  submittedForReviewAt: string | null;
  reviewedAt: string | null;
  returnedForChangesReason: string | null;
  amendments: string | null;
}

export interface UpdateDischargeSummaryContent {
  admissionReason: string | null;
  admissionDiagnosisText: string | null;
  finalDiagnosisId: string | null;
  finalDiagnosisText: string | null;
  relevantHistory: string | null;
  keyFindings: string | null;
  proceduresSummary: string | null;
  surgerySummary: string | null;
  laboratorySummary: string | null;
  radiologySummary: string | null;
  hospitalCourse: string | null;
  conditionAtDischarge: string | null;
  dischargeMedications: string | null;
  followUpInstructions: string | null;
  diet: string | null;
  activity: string | null;
  warningSigns: string | null;
}

/** A discharge summary started but not finalised, on the cross-patient worklist (spec §58). */
export interface DraftDischargeSummaryWorklistItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  finalDiagnosis: string | null;
  preparedBy: string;
  preparedByName: string | null;
  preparedAt: string;
}

@Injectable({ providedIn: 'root' })
export class DischargeSummaryService {
  private readonly apiClient = inject(ApiClient);

  create(patientId: string, encounterId: string, admissionId: string | null): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/discharge-summaries', { patientId, encounterId, admissionId }, crypto.randomUUID());
  }

  update(id: string, content: UpdateDischargeSummaryContent): Observable<void> {
    return this.apiClient.put<void>(`/emr/discharge-summaries/${id}`, content);
  }

  finalize(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/discharge-summaries/${id}/finalize`, {});
  }

  submitForReview(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/discharge-summaries/${id}/submit-for-review`, {});
  }

  returnForChanges(id: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/discharge-summaries/${id}/return-for-changes`, { reason });
  }

  /** A finalised summary is never rewritten; an amendment is appended underneath it. */
  amend(id: string, amendment: string, reason: string): Observable<void> {
    return this.apiClient.post<void>(`/emr/discharge-summaries/${id}/amendments`, { amendment, reason }, crypto.randomUUID());
  }

  getDraftWorklist(): Observable<DraftDischargeSummaryWorklistItem[]> {
    return this.apiClient.get<DraftDischargeSummaryWorklistItem[]>('/emr/discharge-summaries/draft-worklist');
  }

  listForPatient(patientId: string): Observable<DischargeSummary[]> {
    return this.apiClient.get<DischargeSummary[]>(`/emr/discharge-summaries/patient/${patientId}`);
  }
}
