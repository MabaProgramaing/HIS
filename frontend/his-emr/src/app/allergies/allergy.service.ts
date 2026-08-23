import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Allergy, AllergyStatus, RecordAllergyRequest, UpdateAllergyClinicalDetailsRequest } from './allergy.models';

@Injectable({ providedIn: 'root' })
export class AllergyService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, status?: AllergyStatus): Observable<Allergy[]> {
    return this.apiClient.get<Allergy[]>(`/emr/allergies/patient/${patientId}`, { status });
  }

  record(request: RecordAllergyRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/allergies', request, crypto.randomUUID());
  }

  updateClinicalDetails(id: string, request: UpdateAllergyClinicalDetailsRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/allergies/${id}/clinical-details`, request);
  }

  changeStatus(id: string, status: AllergyStatus): Observable<void> {
    return this.apiClient.put<void>(`/emr/allergies/${id}/status`, { status });
  }
}
