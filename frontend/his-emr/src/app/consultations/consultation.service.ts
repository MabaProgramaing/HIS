import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  Consultation,
  ConsultationStatus,
  PendingConsultationWorklistItem,
  RequestConsultationRequest,
} from './consultation.models';

@Injectable({ providedIn: 'root' })
export class ConsultationService {
  private readonly apiClient = inject(ApiClient);

  getPendingWorklist(): Observable<PendingConsultationWorklistItem[]> {
    return this.apiClient.get<PendingConsultationWorklistItem[]>('/emr/consultations/pending-worklist');
  }

  listForPatient(
    patientId: string,
    afterId: string | null,
    pageSize = 20,
    status?: ConsultationStatus,
  ): Observable<PaginatedResponse<Consultation>> {
    return this.apiClient.get<PaginatedResponse<Consultation>>(`/emr/consultations/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
      status,
    });
  }

  request(request: RequestConsultationRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/consultations', request, crypto.randomUUID());
  }

  accept(id: string, consultantId: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/consultations/${id}/accept`, { consultantId });
  }

  complete(id: string, response: string, recommendations: string | null, followUpInstructions: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/consultations/${id}/complete`, { response, recommendations, followUpInstructions });
  }

  decline(id: string, reason: string, reasonItemId: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/consultations/${id}/decline`, { reason, reasonItemId });
  }

  cancel(id: string, reason: string, reasonItemId: string | null = null): Observable<void> {
    return this.apiClient.put<void>(`/emr/consultations/${id}/cancel`, { reason, reasonItemId });
  }
}
