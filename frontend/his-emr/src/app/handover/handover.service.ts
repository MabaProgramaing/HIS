import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { HandoverBoardItem, NursingHandover, NursingShift, RecordHandoverRequest } from './handover.models';

@Injectable({ providedIn: 'root' })
export class HandoverService {
  private readonly apiClient = inject(ApiClient);

  getBoard(wardId: string | null, shiftDate: string, shift: NursingShift): Observable<HandoverBoardItem[]> {
    return this.apiClient.get<HandoverBoardItem[]>('/emr/handover/board', {
      wardId: wardId ?? undefined,
      shiftDate,
      shift,
    });
  }

  listForPatient(patientId: string): Observable<NursingHandover[]> {
    return this.apiClient.get<NursingHandover[]>(`/emr/handover/patient/${patientId}`);
  }

  record(request: RecordHandoverRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/handover', request, crypto.randomUUID());
  }

  update(
    id: string,
    content: { situation: string; background: string | null; assessment: string | null; recommendation: string | null; watchItems: string | null },
  ): Observable<void> {
    return this.apiClient.put<void>(`/emr/handover/${id}`, { id, ...content });
  }

  acknowledge(id: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/handover/${id}/acknowledge`, {});
  }
}
