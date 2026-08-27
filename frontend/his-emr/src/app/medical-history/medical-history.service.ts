import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { MedicalHistory, SocialHistoryCategory } from './medical-history.models';

@Injectable({ providedIn: 'root' })
export class MedicalHistoryService {
  private readonly apiClient = inject(ApiClient);

  getForPatient(patientId: string): Observable<MedicalHistory> {
    return this.apiClient.get<MedicalHistory>(`/emr/medical-history/patient/${patientId}`);
  }

  addPastMedical(request: {
    patientId: string;
    condition: string | null;
    diagnosisDefinitionId?: string | null;
    codeSystem: string | null;
    code: string | null;
    codeDisplay: string | null;
    onsetDate: string | null;
    notes: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/medical-history/past-medical', request, crypto.randomUUID());
  }

  addFamily(request: {
    patientId: string;
    relationship: string | null;
    condition: string | null;
    relationshipItemId?: string | null;
    diagnosisDefinitionId?: string | null;
    codeSystem: string | null;
    code: string | null;
    codeDisplay: string | null;
    ageOfOnset: number | null;
    notes: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/medical-history/family', request, crypto.randomUUID());
  }

  addSocial(request: {
    patientId: string;
    category: SocialHistoryCategory;
    detail: string;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/medical-history/social', request, crypto.randomUUID());
  }
}
