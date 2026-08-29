import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CommissionRule,
  CreateCommissionRuleRequest,
  CreateSalespersonRequest,
  CreateSalesTargetRequest,
  Salesperson,
  SalespersonPerformance,
  SalesTarget,
  TargetAchievement,
} from './salesperson.models';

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

  assignTerritory(id: string, salesTerritoryId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/salespeople/${id}/territory`, { salesTerritoryId });
  }

  assignTeam(id: string, salesTeamId: string | null): Observable<void> {
    return this.apiClient.put<void>(`/billing/salespeople/${id}/team`, { salesTeamId });
  }

  getPerformance(id: string, fiscalPeriodId: string): Observable<SalespersonPerformance> {
    return this.apiClient.get<SalespersonPerformance>(`/billing/salespeople/${id}/performance`, { fiscalPeriodId });
  }

  listTargets(id: string): Observable<SalesTarget[]> {
    return this.apiClient.get<SalesTarget[]>(`/billing/salespeople/${id}/targets`);
  }

  createTarget(id: string, request: CreateSalesTargetRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/salespeople/${id}/targets`, request, idempotencyKey);
  }

  getTargetAchievement(id: string, fiscalPeriodId: string): Observable<TargetAchievement> {
    return this.apiClient.get<TargetAchievement>(`/billing/salespeople/${id}/target-achievement`, { fiscalPeriodId });
  }

  listCommissionRules(id: string): Observable<CommissionRule[]> {
    return this.apiClient.get<CommissionRule[]>(`/billing/salespeople/${id}/commission-rules`);
  }

  createCommissionRule(id: string, request: CreateCommissionRuleRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/billing/salespeople/${id}/commission-rules`, request, idempotencyKey);
  }
}
