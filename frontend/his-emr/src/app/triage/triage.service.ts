import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export interface TriageAssessment {
  id: string;
  patientId: string;
  encounterId: string;
  acuityLevel: number;
  presentingComplaintItemId: string | null;
  presentingComplaint: string;
  painScore: number | null;
  consciousnessLevelItemId: string | null;
  consciousnessLevel: string | null;
  immediateRisks: string | null;
  isolationRequired: boolean;
  isolationReason: string | null;
  vitalSignsId: string | null;
  triagedBy: string;
  triagedAt: string;
}

@Injectable({ providedIn: 'root' })
export class TriageService {
  private readonly apiClient = inject(ApiClient);

  record(request: {
    patientId: string;
    encounterId: string;
    acuityLevel: number;
    presentingComplaint: string | null;
    presentingComplaintItemId?: string | null;
    painScore?: number | null;
    consciousnessLevelItemId?: string | null;
    consciousnessLevel?: string | null;
    immediateRisks?: string | null;
    isolationRequired?: boolean;
    isolationReason?: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/triage', request, crypto.randomUUID());
  }

  listForPatient(patientId: string): Observable<TriageAssessment[]> {
    return this.apiClient.get<TriageAssessment[]>(`/emr/triage/patient/${patientId}`);
  }
}
