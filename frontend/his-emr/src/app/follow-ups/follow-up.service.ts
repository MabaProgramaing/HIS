import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export interface FollowUp {
  id: string;
  patientId: string;
  encounterId: string | null;
  specialtyItemId: string | null;
  specialty: string;
  recommendedDate: string;
  responsibleProviderId: string | null;
  reason: string | null;
  instructions: string | null;
  appointmentReference: string | null;
  status: 'Planned' | 'Scheduled' | 'Completed' | 'Cancelled';
  completedAt: string | null;
}

@Injectable({ providedIn: 'root' })
export class FollowUpService {
  private readonly apiClient = inject(ApiClient);

  create(request: {
    patientId: string;
    specialty: string | null;
    recommendedDate: string;
    specialtyItemId?: string | null;
    encounterId?: string | null;
    reason?: string | null;
    instructions?: string | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/follow-ups', request, crypto.randomUUID());
  }

  schedule(id: string, appointmentReference: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/follow-ups/${id}/schedule`, { appointmentReference });
  }

  complete(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/follow-ups/${id}/complete`, {});
  }

  cancel(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/follow-ups/${id}/cancel`, {});
  }

  listForPatient(patientId: string): Observable<FollowUp[]> {
    return this.apiClient.get<FollowUp[]>(`/emr/follow-ups/patient/${patientId}`);
  }
}
