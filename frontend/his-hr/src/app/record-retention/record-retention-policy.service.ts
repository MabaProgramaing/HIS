import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateRecordRetentionPolicyRequest,
  RecordRetentionPolicy,
  RetentionComplianceRecord,
  ReviseRecordRetentionPolicyRequest,
} from './record-retention-policy.models';

@Injectable({ providedIn: 'root' })
export class RecordRetentionPolicyService {
  private readonly apiClient = inject(ApiClient);

  list(category: number | null, facilityId: string | null, includeInactive: boolean): Observable<RecordRetentionPolicy[]> {
    return this.apiClient.get<RecordRetentionPolicy[]>('/hr/record-retention-policies', {
      category: category ?? undefined,
      facilityId: facilityId ?? undefined,
      includeInactive,
    });
  }

  create(request: CreateRecordRetentionPolicyRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/record-retention-policies', request, idempotencyKey);
  }

  revise(request: ReviseRecordRetentionPolicyRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/hr/record-retention-policies/${request.previousPolicyId}/revise`, request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/record-retention-policies/${id}/active`, { isActive });
  }

  listEmployeeFilesPastRetention(): Observable<RetentionComplianceRecord[]> {
    return this.apiClient.get<RetentionComplianceRecord[]>('/hr/record-retention-policies/employee-files/past-retention');
  }
}
