import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CalibrationAdjustment, CalibrationSession, CreateCalibrationSessionRequest, RecordCalibrationAdjustmentRequest } from './calibration-sessions.models';

@Injectable({ providedIn: 'root' })
export class CalibrationSessionService {
  private readonly apiClient = inject(ApiClient);

  list(cycleId: string | null, status: number | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<CalibrationSession>> {
    return this.apiClient.get<OffsetPagedResponse<CalibrationSession>>('/hr/calibration-sessions', {
      cycleId: cycleId ?? undefined,
      status: status ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  getById(id: string): Observable<CalibrationSession> {
    return this.apiClient.get<CalibrationSession>(`/hr/calibration-sessions/${id}`);
  }

  create(request: CreateCalibrationSessionRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/calibration-sessions', request, idempotencyKey);
  }

  close(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/calibration-sessions/${id}/close`, {});
  }

  listAdjustments(id: string): Observable<CalibrationAdjustment[]> {
    return this.apiClient.get<CalibrationAdjustment[]>(`/hr/calibration-sessions/${id}/adjustments`);
  }

  recordAdjustment(id: string, request: RecordCalibrationAdjustmentRequest): Observable<string> {
    return this.apiClient.post<string>(`/hr/calibration-sessions/${id}/adjustments`, request);
  }
}
