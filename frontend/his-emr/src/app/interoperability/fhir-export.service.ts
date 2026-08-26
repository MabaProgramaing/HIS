import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export type FhirResourceType = 'Patient' | 'Encounter' | 'Condition' | 'AllergyIntolerance' | 'MedicationRequest';

/** Read-only FHIR R4 export endpoints (spec §74/§75); the id is the internal resource id. */
@Injectable({ providedIn: 'root' })
export class FhirExportService {
  private readonly apiClient = inject(ApiClient);

  get(resourceType: FhirResourceType, id: string): Observable<object> {
    return this.apiClient.get<object>(`/emr/fhir/r4/${resourceType}/${id}`);
  }
}
