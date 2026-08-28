import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateSalespersonRequest, Salesperson, SalespersonPerformance } from './salesperson.models';

@Injectable({ providedIn: 'root' })
export class SalespersonService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<Salesperson[]> {
    return this.apiClient.get<Salesperson[]>('/billing/salespeople', { includeInactive });
  }

  create(request: CreateSalespersonRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/salespeople', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/salespeople/${id}/active`, { isActive });
  }

  getPerformance(id: string, fiscalPeriodId: string): Observable<SalespersonPerformance> {
    return this.apiClient.get<SalespersonPerformance>(`/billing/salespeople/${id}/performance`, { fiscalPeriodId });
  }
}
