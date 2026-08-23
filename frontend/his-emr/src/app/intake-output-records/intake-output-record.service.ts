import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { IntakeOutputRecord, IntakeOutputTotals, RecordIntakeOutputRequest } from './intake-output-record.models';

@Injectable({ providedIn: 'root' })
export class IntakeOutputRecordService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<IntakeOutputRecord>> {
    return this.apiClient.get<PaginatedResponse<IntakeOutputRecord>>(`/emr/intake-output/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  getTotals(patientId: string, from: string, to: string): Observable<IntakeOutputTotals> {
    return this.apiClient.get<IntakeOutputTotals>(`/emr/intake-output/patient/${patientId}/totals`, { from, to });
  }

  record(request: RecordIntakeOutputRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/intake-output', request, crypto.randomUUID());
  }
}
