import { Injectable, inject } from '@angular/core';
import { ApiClient, PaginatedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CarePlan, CarePlanStatus, CreateCarePlanRequest } from './care-plan.models';

@Injectable({ providedIn: 'root' })
export class CarePlanService {
  private readonly apiClient = inject(ApiClient);

  listForPatient(patientId: string, afterId: string | null, pageSize = 20, status?: CarePlanStatus): Observable<PaginatedResponse<CarePlan>> {
    return this.apiClient.get<PaginatedResponse<CarePlan>>(`/emr/care-plans/patient/${patientId}`, {
      afterId: afterId ?? undefined,
      pageSize,
      status,
    });
  }

  create(request: CreateCarePlanRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/emr/care-plans', request, crypto.randomUUID());
  }

  recordProgress(id: string, progress: string): Observable<void> {
    return this.apiClient.put<void>(`/emr/care-plans/${id}/progress`, { progress });
  }

  setOutcomeTarget(id: string, instrumentCode: string | null, targetScore: number | null, targetDate: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/care-plans/${id}/outcome-target`, { instrumentCode, targetScore, targetDate });
  }

  close(id: string, status: CarePlanStatus, outcome: string | null): Observable<void> {
    return this.apiClient.put<void>(`/emr/care-plans/${id}/close`, { status, outcome });
  }
}
