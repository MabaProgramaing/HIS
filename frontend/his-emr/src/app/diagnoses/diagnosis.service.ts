import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { DiagnosisStatus, AddDiagnosisRequest, Diagnosis } from './diagnosis.models';

@Injectable({ providedIn: 'root' })
export class DiagnosisService {
  private readonly apiClient = inject(ApiClient);

  listForEncounter(encounterId: string): Observable<Diagnosis[]> {
    return this.apiClient.get<Diagnosis[]>(`/emr/diagnoses/encounter/${encounterId}`);
  }

  listForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<Diagnosis>> {
    return this.apiClient.get<PaginatedResponse<Diagnosis>>(`/emr/diagnoses/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  updateStatus(id: string, status: DiagnosisStatus): Observable<void> {
    return this.apiClient.put<void>(`/emr/diagnoses/${id}/status`, { status });
  }

  add(request: AddDiagnosisRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/diagnoses', request, crypto.randomUUID());
  }
}
