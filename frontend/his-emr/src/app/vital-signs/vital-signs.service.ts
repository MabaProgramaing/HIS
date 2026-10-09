import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CorrectVitalSignsRequest, RecordVitalSignsRequest, VitalSigns } from './vital-signs.models';

export interface EwsResult {
  total: number;
  components: { parameter: string; value: string; points: number }[];
  unscoredParameters: string[];
  source: string;
}

export interface PatientEws {
  vitalSignsId: string;
  recordedAt: string;
  result: EwsResult;
}

@Injectable({ providedIn: 'root' })
export class VitalSignsService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, afterId: string | null, pageSize = 20): Observable<PaginatedResponse<VitalSigns>> {
    return this.apiClient.get<PaginatedResponse<VitalSigns>>(`/emr/vital-signs/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
    });
  }

  getLatestForPatient(patientId: string): Observable<VitalSigns | null> {
    return this.apiClient.get<VitalSigns | null>(`/emr/vital-signs/patient/${patientId}/latest`);
  }

  record(request: RecordVitalSignsRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/vital-signs', request, crypto.randomUUID());
  }

  /** Withdraws the reading and records the corrected one in its place; returns the new reading's id. */
  correct(id: string, request: CorrectVitalSignsRequest): Observable<string> {
    return this.apiClient.post<string>(`/emr/vital-signs/${id}/corrections`, request, crypto.randomUUID());
  }

  markEnteredInError(id: string, reasonItemId: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/vital-signs/${id}/entered-in-error`, { reasonItemId });
  }

  earlyWarningTrend(patientId: string, take = 20): Observable<PatientEws[]> {
    return this.apiClient.get<PatientEws[]>(`/emr/vital-signs/early-warning/${patientId}/trend`, { take });
  }
}
