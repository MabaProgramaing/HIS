import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AttendanceRecalculationBacklogItem, AttendanceRecord, RawAttendanceTransaction } from './attendance.models';

export interface RecordManualPunchRequest {
  employeeId: string;
  punchTimestamp: string;
  punchType: number;
  source: number;
  location: string | null;
}

@Injectable({ providedIn: 'root' })
export class AttendanceService {
  private readonly apiClient = inject(ApiClient);

  listRecords(employeeId: string | null, dateFrom: string, dateTo: string, exceptionsOnly: boolean): Observable<AttendanceRecord[]> {
    return this.apiClient.get<AttendanceRecord[]>('/hr/attendance/records', {
      employeeId: employeeId ?? undefined,
      dateFrom,
      dateTo,
      exceptionsOnly,
    });
  }

  recalculate(employeeId: string, dateFrom: string, dateTo: string): Observable<void> {
    return this.apiClient.post<void>('/hr/attendance/recalculate', { employeeId, dateFrom, dateTo }, crypto.randomUUID());
  }

  listRawTransactions(employeeId: string | null, deviceId: string | null, dateFrom: string, dateTo: string): Observable<RawAttendanceTransaction[]> {
    return this.apiClient.get<RawAttendanceTransaction[]>('/hr/raw-attendance', {
      employeeId: employeeId ?? undefined,
      deviceId: deviceId ?? undefined,
      dateFrom,
      dateTo,
    });
  }

  recordManualPunch(request: RecordManualPunchRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/raw-attendance/manual', request, idempotencyKey);
  }

  getRecalculationBacklog(): Observable<AttendanceRecalculationBacklogItem[]> {
    return this.apiClient.get<AttendanceRecalculationBacklogItem[]>('/hr/raw-attendance/recalculation-backlog');
  }
}
