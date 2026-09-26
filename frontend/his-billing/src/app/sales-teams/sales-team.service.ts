import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateSalesTeamRequest, SalesTeam, TeamPerformance } from './sales-team.models';

@Injectable({ providedIn: 'root' })
export class SalesTeamService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<SalesTeam[]> {
    return this.apiClient.get<SalesTeam[]>('/billing/sales-teams', { includeInactive });
  }

  create(request: CreateSalesTeamRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/sales-teams', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/sales-teams/${id}/active`, { isActive });
  }

  getPerformance(id: string, fiscalPeriodId: string): Observable<TeamPerformance> {
    return this.apiClient.get<TeamPerformance>(`/billing/sales-teams/${id}/performance`, { fiscalPeriodId });
  }
}
