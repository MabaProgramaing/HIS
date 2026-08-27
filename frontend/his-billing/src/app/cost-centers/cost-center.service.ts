import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CostCenter, CreateCostCenterRequest } from './cost-center.models';

@Injectable({ providedIn: 'root' })
export class CostCenterService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<CostCenter[]> {
    return this.apiClient.get<CostCenter[]>('/billing/cost-centers', { includeInactive });
  }

  create(request: CreateCostCenterRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/cost-centers', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/cost-centers/${id}/active`, { isActive });
  }
}
