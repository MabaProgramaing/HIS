import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateSchedulingPolicyRequest, ReviseSchedulingPolicyRequest, SchedulingPolicy } from './scheduling-policy.models';

@Injectable({ providedIn: 'root' })
export class SchedulingPolicyService {
  private readonly apiClient = inject(ApiClient);

  list(facilityId: string | null, includeInactive: boolean): Observable<SchedulingPolicy[]> {
    return this.apiClient.get<SchedulingPolicy[]>('/hr/scheduling-policies', {
      facilityId: facilityId ?? undefined,
      includeInactive,
    });
  }

  create(request: CreateSchedulingPolicyRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/scheduling-policies', request, idempotencyKey);
  }

  revise(request: ReviseSchedulingPolicyRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/scheduling-policies/${request.previousPolicyId}/revise`, request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/scheduling-policies/${id}/active`, { isActive });
  }
}
