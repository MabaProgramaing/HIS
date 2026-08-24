import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreatePregnancyRecordRequest, PregnancyRecord, PregnancyStatus } from './pregnancy-record.models';

@Injectable({ providedIn: 'root' })
export class PregnancyRecordService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string): Observable<PregnancyRecord[]> {
    return this.apiClient.get<PregnancyRecord[]>(`/emr/pregnancy-records/patient/${patientId}`);
  }

  create(request: CreatePregnancyRecordRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/pregnancy-records', request, crypto.randomUUID());
  }

  conclude(id: string, status: PregnancyStatus, concludedDate: string, outcome: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/pregnancy-records/${id}/conclude`, { status, concludedDate, outcome });
  }
}
