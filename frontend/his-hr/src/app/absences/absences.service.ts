import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AbsenceRecord } from './absences.models';

@Injectable({ providedIn: 'root' })
export class AbsenceService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, absenceType: number | null, dateFrom: string | null, dateTo: string | null): Observable<AbsenceRecord[]> {
    return this.apiClient.get<AbsenceRecord[]>('/hr/absences', {
      employeeId: employeeId ?? undefined,
      absenceType: absenceType ?? undefined,
      dateFrom: dateFrom || undefined,
      dateTo: dateTo || undefined,
    });
  }

  reconcile(employeeId: string, dateFrom: string, dateTo: string): Observable<number> {
    return this.apiClient.post<number>('/hr/absences/reconcile', { employeeId, dateFrom, dateTo }, crypto.randomUUID());
  }

  reclassify(id: string, absenceType: number, leaveRequestId: string | null, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/absences/${id}/reclassify`, { absenceType, leaveRequestId, notes });
  }

  escalate(id: string, escalatedBy: string, notes: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/absences/${id}/escalate`, { escalatedBy, notes });
  }
}
