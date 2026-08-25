import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateProfitCenterRequest, ProfitCenter } from './profit-center.models';

@Injectable({ providedIn: 'root' })
export class ProfitCenterService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive = false): Observable<ProfitCenter[]> {
    return this.apiClient.get<ProfitCenter[]>('/billing/profit-centers', { includeInactive });
  }

  create(request: CreateProfitCenterRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/billing/profit-centers', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/billing/profit-centers/${id}/active`, { isActive });
  }
}
