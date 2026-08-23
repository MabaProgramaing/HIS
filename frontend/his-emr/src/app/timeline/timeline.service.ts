import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ClinicalTimelineEvent } from './timeline.models';

@Injectable({ providedIn: 'root' })
export class TimelineService {
  private readonly apiClient = inject(ApiClient);

  getForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<ClinicalTimelineEvent>> {
    return this.apiClient.get<PaginatedResponse<ClinicalTimelineEvent>>(`/emr/patients/${patientId}/timeline`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }
}
