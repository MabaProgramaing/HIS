import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ActiveAlertWorklistItem, ClinicalAlert, ClinicalAlertStatus } from './clinical-alert.models';

@Injectable({ providedIn: 'root' })
export class ClinicalAlertService {
  private readonly apiClient = inject(ApiClient);

  getActiveWorklist(): Observable<ActiveAlertWorklistItem[]> {
    return this.apiClient.get<ActiveAlertWorklistItem[]>('/emr/alerts/active-worklist');
  }

  listForPatient(patientId: string, afterId: string | null, pageSize = 20, status?: ClinicalAlertStatus): Observable<PaginatedResponse<ClinicalAlert>> {
    return this.apiClient.get<PaginatedResponse<ClinicalAlert>>(`/emr/alerts/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
      status,
    });
  }

  acknowledge(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/alerts/${id}/acknowledge`, {});
  }

  override(id: string, reason: string, reasonItemId: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/alerts/${id}/override`, { reason, reasonItemId });
  }
}
