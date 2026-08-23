import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePatientRequest, Patient, UpdatePatientDemographicsRequest } from './patient.models';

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
}
