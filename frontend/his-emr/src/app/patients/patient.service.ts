import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreatePatientRequest,
  DuplicateCandidate,
  Patient,
  PatientClinicalFilters,
  PatientConfidentialityLevel,
  PatientSearchResult,
  UpdatePatientDemographicsRequest,
  UpdatePatientExtendedDemographicsRequest,
} from './patient.models';
import { PatientChartContext } from '../chart/patient-chart-context.models';

@Injectable({ providedIn: 'root' })
export class PatientService {
  private readonly apiClient = inject(ApiClient);

  search(
    search: string | null,
    afterId: string | null,
    pageSize = 20,
    filters: PatientClinicalFilters = {},
  ): Observable<PaginatedResponse<PatientSearchResult>> {
    return this.apiClient.get<PaginatedResponse<PatientSearchResult>>('/emr/patients', {
      search: search ?? undefined,
      afterId: afterId ?? undefined,
      pageSize,
      diagnosisDefinitionId: filters.diagnosisDefinitionId ?? undefined,
      conditionSearch: filters.conditionSearch ?? undefined,
      encounterType: filters.encounterType ?? undefined,
      departmentItemId: filters.departmentItemId ?? undefined,
      admittedOnly: filters.admittedOnly ?? undefined,
      seenSince: filters.seenSince ?? undefined,
    });
  }

  getById(id: string): Observable<Patient> {
    return this.apiClient.get<Patient>(`/emr/patients/${id}`);
  }

  getChartContext(id: string): Observable<PatientChartContext> {
    return this.apiClient.get<PatientChartContext>(`/emr/patients/${id}/chart-context`);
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
