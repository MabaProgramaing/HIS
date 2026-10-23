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
  /** Free-text reference from before follow-ups were linked to appointments; read-only. */
  appointmentReference: string | null;
  status: 'Planned' | 'Scheduled' | 'Completed' | 'Cancelled';
  completedAt: string | null;
  /** The appointment booked for this follow-up. */
  appointmentId: string | null;
  appointmentStartAt: string | null;
  appointmentDepartment: string | null;
  appointmentStatus: string | null;
  /** Outcome measures (instrument codes) this follow-up asks for, and those already taken at it. */
  requiredOutcomeInstruments: string[] | null;
  recordedOutcomeInstruments: string[] | null;
}

/** One follow-up on the calendar, with its patient named (GET /emr/follow-ups/calendar). */
export interface FollowUpCalendarItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  patientMrn: string;
  specialtyItemId: string | null;
  specialty: string;
  recommendedDate: string;
  responsibleProviderId: string | null;
  reason: string | null;
  appointmentReference: string | null;
  status: FollowUp['status'];
  appointmentId: string | null;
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
    requiredOutcomeInstruments?: string[] | null;
  }): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/follow-ups', request, crypto.randomUUID());
  }

  /** Links an appointment the patient already has. Booking from the follow-up links it in the same step. */
  linkAppointment(id: string, appointmentId: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/follow-ups/${id}/appointment`, { appointmentId });
  }

  /** Replaces the outcome measures the follow-up asks for; an empty list asks for none. */
  setOutcomeMeasures(id: string, instrumentCodes: string[]): Observable<void> {
    return this.apiClient.put<void>(`/emr/follow-ups/${id}/outcome-measures`, { instrumentCodes });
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

  /** Follow-ups due between two dates inclusive (yyyy-MM-dd; at most 62 days apart), optionally one provider's. */
  calendar(from: string, to: string, responsibleProviderId: string | null = null): Observable<FollowUpCalendarItem[]> {
    return this.apiClient.get<FollowUpCalendarItem[]>('/emr/follow-ups/calendar', {
      from,
      to,
      responsibleProviderId: responsibleProviderId ?? undefined,
    });
  }
}
