import { Injectable, inject } from '@angular/core';
import { ApiClient, OffsetPagedResponse } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateVaccinationRecordRequest, VaccinationRecord } from './vaccinations.models';

@Injectable({ providedIn: 'root' })
export class VaccinationService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<VaccinationRecord>> {
    return this.apiClient.get<OffsetPagedResponse<VaccinationRecord>>('/hr/vaccinations', {
      employeeId: employeeId ?? undefined,
      pageNumber,
      pageSize,
    });
  }

  listExpiring(daysAhead: number, pageNumber = 1, pageSize = 50): Observable<OffsetPagedResponse<VaccinationRecord>> {
    return this.apiClient.get<OffsetPagedResponse<VaccinationRecord>>('/hr/vaccinations/expiring', {
      daysAhead,
      pageNumber,
      pageSize,
    });
  }

  create(request: CreateVaccinationRecordRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/vaccinations', request, idempotencyKey);
  }

  recordTiterResult(id: string, titerResult: string, immunityStatus: number): Observable<void> {
    return this.apiClient.put<void>(`/hr/vaccinations/${id}/titer-result`, { titerResult, immunityStatus });
  }
}
