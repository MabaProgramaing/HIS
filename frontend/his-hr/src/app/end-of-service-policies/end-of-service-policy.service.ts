import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateEndOfServicePolicyRequest,
  EndOfServicePolicy,
  ReviseEndOfServicePolicyRequest,
} from './end-of-service-policy.models';

@Injectable({ providedIn: 'root' })
export class EndOfServicePolicyService {
  private readonly apiClient = inject(ApiClient);

  list(facilityId: string | null, includeInactive: boolean): Observable<EndOfServicePolicy[]> {
    return this.apiClient.get<EndOfServicePolicy[]>('/hr/end-of-service-policies', {
      facilityId: facilityId ?? undefined,
      includeInactive,
    });
  }

  create(request: CreateEndOfServicePolicyRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/end-of-service-policies', request, idempotencyKey);
  }

  revise(request: ReviseEndOfServicePolicyRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/end-of-service-policies/${request.previousPolicyId}/revise`, request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/end-of-service-policies/${id}/active`, { isActive });
  }
}
