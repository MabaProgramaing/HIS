import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateSalesTerritoryRequest, SalesTerritory, TerritoryPerformance } from './sales-territory.models';

@Injectable({ providedIn: 'root' })
export class SalesTerritoryService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<SalesTerritory[]> {
    return this.apiClient.get<SalesTerritory[]>('/billing/sales-territories', { includeInactive });
  }

  create(request: CreateSalesTerritoryRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/sales-territories', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/sales-territories/${id}/active`, { isActive });
  }

  getPerformance(id: string, fiscalPeriodId: string): Observable<TerritoryPerformance> {
    return this.apiClient.get<TerritoryPerformance>(`/billing/sales-territories/${id}/performance`, { fiscalPeriodId });
  }
}
