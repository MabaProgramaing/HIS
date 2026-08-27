import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { RecordVitalSignsRequest, UpdateVitalSignsRequest, VitalSigns } from './vital-signs.models';

@Injectable({ providedIn: 'root' })
export class VitalSignsService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<VitalSigns>> {
    return this.apiClient.get<PaginatedResponse<VitalSigns>>(`/emr/vital-signs/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  getLatestForPatient(patientId: string): Observable<VitalSigns | null> {
    return this.apiClient.get<VitalSigns | null>(`/emr/vital-signs/patient/${patientId}/latest`);
  }

  record(request: RecordVitalSignsRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/vital-signs', request, crypto.randomUUID());
  }

  update(request: UpdateVitalSignsRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/vital-signs/${request.id}`, request);
  }
}
