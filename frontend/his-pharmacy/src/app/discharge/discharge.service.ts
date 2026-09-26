import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { AddDischargeLineRequest, DischargeMedicationStatus, DischargePlan } from './discharge.models';

/** Discharge medication (spec §30; HIS-095): the take-home supply and its readiness. */
@Injectable({ providedIn: 'root' })
export class DischargeService {
  private readonly apiClient = inject(ApiClient);

  board(wardId: string | null = null, unreadyOnly = true): Observable<DischargePlan[]> {
    return this.apiClient.get<DischargePlan[]>('/pharmacy/discharge/board', {
      wardId: wardId ?? undefined,
      unreadyOnly,
    });
  }

  plan(planId: string): Observable<DischargePlan[]> {
    return this.apiClient.get<DischargePlan[]>(`/pharmacy/discharge/plans/${planId}`);
  }

  forPatient(patientId: string): Observable<DischargePlan[]> {
    return this.apiClient.get<DischargePlan[]>(`/pharmacy/discharge/patients/${patientId}`);
  }

  addLine(planId: string, request: AddDischargeLineRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/discharge/plans/${planId}/lines`, request);
  }

  removeLine(lineId: string): Observable<{ id: string }> {
    return this.apiClient.delete<{ id: string }>(`/pharmacy/discharge/lines/${lineId}`);
  }

  supply(
    lineId: string,
    options: { dispenseId?: string | null; counselingRecordId?: string | null; labelPrinted?: boolean; notes?: string | null } = {},
  ): Observable<DischargeMedicationStatus> {
    return this.apiClient.post<DischargeMedicationStatus>(`/pharmacy/discharge/lines/${lineId}/supply`, {
      dispenseId: options.dispenseId ?? null,
      counselingRecordId: options.counselingRecordId ?? null,
      labelPrinted: options.labelPrinted ?? false,
      notes: options.notes ?? null,
    });
  }
}
