import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreatePatientRequest,
  DuplicateCandidate,
  Patient,
  PatientConfidentialityLevel,
  UpdatePatientDemographicsRequest,
  UpdatePatientExtendedDemographicsRequest,
} from './patient.models';

@Injectable({ providedIn: 'root' })
export class PatientService {
  private readonly apiClient = inject(ApiClient);

  search(search: string | null, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<Patient>> {
    return this.apiClient.get<PaginatedResponse<Patient>>('/emr/patients', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  getById(id: string): Observable<Patient> {
    return this.apiClient.get<Patient>(`/emr/patients/${id}`);
  }

  create(request: CreatePatientRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/patients', request);
  }

  updateDemographics(request: UpdatePatientDemographicsRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/patients/${request.id}`, request);
  }

  classifyConfidentiality(id: string, level: PatientConfidentialityLevel): Observable<void> {
    return this.apiClient.put<void>(`/emr/patients/${id}/confidentiality`, { level });
  }

  updateExtendedDemographics(request: UpdatePatientExtendedDemographicsRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/patients/${request.patientId}/extended-demographics`, request);
  }

  markDeceased(id: string, deceasedAt: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/patients/${id}/deceased`, { deceasedAt });
  }

  setVip(id: string, isVip: boolean): Observable<void> {
    return this.apiClient.put<void>(`/emr/patients/${id}/vip`, { isVip });
  }

  findDuplicateCandidates(id: string): Observable<DuplicateCandidate[]> {
    return this.apiClient.get<DuplicateCandidate[]>(`/emr/patients/${id}/duplicate-candidates`);
  }

  recordBreakGlassAccess(id: string, reason: string): Observable<void> {
    return this.apiClient.post<void>(`/emr/patients/${id}/break-glass`, { reason });
  }
}
