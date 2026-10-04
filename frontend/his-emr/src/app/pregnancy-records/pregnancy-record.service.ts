import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreatePregnancyRecordRequest,
  LaborEpisode,
  PregnancyRecord,
  PregnancyStatus,
  RecordDeliveryRequest,
  RecordLaborObservationRequest,
} from './pregnancy-record.models';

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

  laborWorkspace(patientId: string): Observable<LaborEpisode[]> {
    return this.apiClient.get<LaborEpisode[]>(`/emr/pregnancy-records/labor-workspace/${patientId}`);
  }

  startLabor(pregnancyRecordId: string, startedAt: string | null, membranesRupturedAt: string | null): Observable<string> {
    return this.apiClient.post<string>(
      `/emr/pregnancy-records/${pregnancyRecordId}/labor`,
      { startedAt, membranesRupturedAt },
      crypto.randomUUID(),
    );
  }

  recordObservation(laborId: string, request: RecordLaborObservationRequest): Observable<string> {
    return this.apiClient.post<string>(`/emr/pregnancy-records/labor/${laborId}/observations`, request, crypto.randomUUID());
  }

  recordMembraneRupture(laborId: string, rupturedAt: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/pregnancy-records/labor/${laborId}/membrane-rupture`, { rupturedAt });
  }

  cancelLabor(laborId: string, reason: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/pregnancy-records/labor/${laborId}/cancel`, { reason });
  }

  /** Ties a newborn on a recorded delivery to the baby's own (later registered) patient chart. */
  linkNewbornChart(newbornId: string, newbornPatientId: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/pregnancy-records/newborns/${newbornId}/chart`, { newbornPatientId });
  }

  recordDelivery(laborId: string, request: RecordDeliveryRequest): Observable<string> {
    return this.apiClient.post<string>(`/emr/pregnancy-records/labor/${laborId}/delivery`, request, crypto.randomUUID());
  }
}
