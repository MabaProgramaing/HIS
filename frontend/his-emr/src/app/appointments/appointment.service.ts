import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { Appointment, AppointmentSlot, AppointmentStatus, ClinicSchedule, ClinicScheduleRequest } from './appointment.models';

@Injectable({ providedIn: 'root' })
export class AppointmentService {
  private readonly apiClient = inject(ApiClient);

  list(filter: {
    from: string;
    to: string;
    providerId?: string | null;
    departmentItemId?: string | null;
    status?: AppointmentStatus | null;
  }): Observable<Appointment[]> {
    return this.apiClient.get<Appointment[]>('/emr/appointments', {
      from: filter.from,
      to: filter.to,
      providerId: filter.providerId ?? undefined,
      departmentItemId: filter.departmentItemId ?? undefined,
      status: filter.status ?? undefined,
    });
  }

  get(id: string): Observable<Appointment> {
    return this.apiClient.get<Appointment>(`/emr/appointments/${id}`);
  }

  listForPatient(patientId: string): Observable<Appointment[]> {
    return this.apiClient.get<Appointment[]>(`/emr/appointments/patient/${patientId}`);
  }

  slots(providerId: string, date: string, departmentItemId?: string | null): Observable<AppointmentSlot[]> {
    return this.apiClient.get<AppointmentSlot[]>('/emr/appointments/slots', {
      providerId,
      date,
      departmentItemId: departmentItemId ?? undefined,
    });
  }

  book(request: {
    patientId: string;
    providerId: string;
    departmentItemId: string;
    startAt: string;
    durationMinutes?: number | null;
    reasonItemId?: string | null;
    notes?: string | null;
  }): Observable<string> {
    return this.apiClient.post<string>('/emr/appointments', request, crypto.randomUUID());
  }

  reschedule(id: string, startAt: string, durationMinutes?: number | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/appointments/${id}/reschedule`, { startAt, durationMinutes: durationMinutes ?? null });
  }

  checkIn(id: string): Observable<number> {
    return this.apiClient.put<number>(`/emr/appointments/${id}/check-in`, {});
  }

  cancel(id: string, reasonItemId: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/appointments/${id}/cancel`, { reasonItemId });
  }

  markNoShow(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/appointments/${id}/no-show`, {});
  }

  complete(id: string, encounterId: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/appointments/${id}/complete`, { encounterId });
  }

  listSchedules(filter: { providerId?: string | null; departmentItemId?: string | null; includeInactive?: boolean } = {}): Observable<ClinicSchedule[]> {
    return this.apiClient.get<ClinicSchedule[]>('/emr/appointments/schedules', {
      providerId: filter.providerId ?? undefined,
      departmentItemId: filter.departmentItemId ?? undefined,
      includeInactive: filter.includeInactive ?? undefined,
    });
  }

  createSchedule(request: ClinicScheduleRequest & { providerId: string }): Observable<string> {
    return this.apiClient.post<string>('/emr/appointments/schedules', request, crypto.randomUUID());
  }

  updateSchedule(id: string, request: ClinicScheduleRequest): Observable<void> {
    return this.apiClient.put<void>(`/emr/appointments/schedules/${id}`, request);
  }

  setScheduleActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/emr/appointments/schedules/${id}/active`, { isActive });
  }
}
