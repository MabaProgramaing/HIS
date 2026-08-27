import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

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
  status: 'Draft' | 'Final';
  preparedBy: string;
  preparedAt: string;
  finalizedBy: string | null;
  finalizedAt: string | null;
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

  listForPatient(patientId: string): Observable<DischargeSummary[]> {
    return this.apiClient.get<DischargeSummary[]>(`/emr/discharge-summaries/patient/${patientId}`);
  }
}
