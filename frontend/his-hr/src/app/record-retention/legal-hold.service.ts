import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { LegalHold, PlaceLegalHoldRequest } from './legal-hold.models';

@Injectable({ providedIn: 'root' })
export class LegalHoldService {
  private readonly apiClient = inject(ApiClient);

  list(employeeId: string | null, includeLifted: boolean): Observable<LegalHold[]> {
    return this.apiClient.get<LegalHold[]>('/hr/legal-holds', {
      employeeId: employeeId ?? undefined,
      includeLifted,
    });
  }

  place(request: PlaceLegalHoldRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/legal-holds', request, idempotencyKey);
  }

  lift(id: string, idempotencyKey: string): Observable<void> {
    return this.apiClient.post<void>(`/hr/legal-holds/${id}/lift`, {}, idempotencyKey);
  }
}
