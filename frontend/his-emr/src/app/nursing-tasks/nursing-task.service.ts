import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateNursingTaskRequest, NursingTask, NursingTaskType, WardNursingWorklist } from './nursing-task.models';

@Injectable({ providedIn: 'root' })
export class NursingTaskService {
  private readonly apiClient = inject(ApiClient);
  private readonly base = '/emr/nursing-tasks';

  forPatient(patientId: string): Observable<NursingTask[]> {
    return this.apiClient.get<NursingTask[]>(`${this.base}/patient/${patientId}`);
  }

  worklist(wardId: string): Observable<WardNursingWorklist> {
    return this.apiClient.get<WardNursingWorklist>(`${this.base}/ward/${wardId}`);
  }

  create(request: CreateNursingTaskRequest): Observable<string> {
    return this.apiClient.post<string>(this.base, request, crypto.randomUUID());
  }

  claim(id: string): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/${id}/claim`, {});
  }

  assign(id: string, nurseId: string): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/${id}/assign`, { nurseId });
  }

  release(id: string): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/${id}/release`, {});
  }

  complete(id: string, note: string | null): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/${id}/complete`, { note });
  }

  cancel(id: string, reasonItemId: string, wholeSeries: boolean): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/${id}/cancel`, { reasonItemId, wholeSeries });
  }

  takeCharge(wardId: string): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/ward/${wardId}/charge`, {});
  }

  releaseCharge(wardId: string): Observable<void> {
    return this.apiClient.delete<void>(`${this.base}/ward/${wardId}/charge`);
  }

  types(): Observable<NursingTaskType[]> {
    return this.apiClient.get<NursingTaskType[]>(`${this.base}/types`);
  }

  setGrace(taskTypeItemId: string, graceMinutes: number): Observable<void> {
    return this.apiClient.put<void>(`${this.base}/types/${taskTypeItemId}/grace`, { graceMinutes });
  }
}
