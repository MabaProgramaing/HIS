import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { ImagingStudy, ImagingStudyStatus, OrderImagingStudyRequest } from './imaging-study.models';

@Injectable({ providedIn: 'root' })
export class ImagingStudyService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<ImagingStudy>> {
    return this.apiClient.get<PaginatedResponse<ImagingStudy>>(`/emr/imaging-studies/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  order(request: OrderImagingStudyRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/imaging-studies', request, crypto.randomUUID());
  }

  recordReport(id: string, report: string, impression: string | null, findings: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/imaging-studies/${id}/report`, { report, impression, findings });
  }

  changeStatus(id: string, targetStatus: ImagingStudyStatus): Observable<void> {
    return this.apiClient.put<void>(`/emr/imaging-studies/${id}/status`, { id, targetStatus });
  }
}
