import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AnatomicalFinding, FindingClinicalStatus, RecordAnatomicalFindingRequest } from './anatomical-finding.models';

@Injectable({ providedIn: 'root' })
export class AnatomicalFindingService {
  private readonly apiClient = inject(ApiClient);

  getById(id: string): Observable<AnatomicalFinding> {
    return this.apiClient.get<AnatomicalFinding>(`/emr/anatomical-findings/${id}`);
  }

  listForPatient(
    patientId: string,
    anatomicalStructureId?: string | null,
    clinicalStatus?: FindingClinicalStatus | null,
  ): Observable<AnatomicalFinding[]> {
    return this.apiClient.get<AnatomicalFinding[]>(`/emr/anatomical-findings/patient/${patientId}`, {
      anatomicalStructureId: anatomicalStructureId ?? undefined,
      clinicalStatus: clinicalStatus ?? undefined,
    });
  }

  record(request: RecordAnatomicalFindingRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/anatomical-findings', request, crypto.randomUUID());
  }

  updateStatus(id: string, status: FindingClinicalStatus, resolutionDate: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/anatomical-findings/${id}/status`, { status, resolutionDate });
  }

  linkDiagnoses(id: string, suspectedDiagnosisId: string | null, confirmedDiagnosisId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/anatomical-findings/${id}/diagnoses`, { suspectedDiagnosisId, confirmedDiagnosisId });
  }
}
