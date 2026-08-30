import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateLeaveTypeRequest, LeavePolicy, LeavePolicyFormValue, LeaveType, UpdateLeaveTypeRequest } from './leave-config.models';

@Injectable({ providedIn: 'root' })
export class LeaveTypeService {
  private readonly apiClient = inject(ApiClient);

  list(includeInactive: boolean): Observable<LeaveType[]> {
    return this.apiClient.get<LeaveType[]>('/hr/leave-types', { includeInactive });
  }

  create(request: CreateLeaveTypeRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/leave-types', request, idempotencyKey);
  }

  update(request: UpdateLeaveTypeRequest): Observable<void> {
    return this.apiClient.put<void>(`/hr/leave-types/${request.id}`, request);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/leave-types/${id}/active`, { isActive });
  }
}

@Injectable({ providedIn: 'root' })
export class LeavePolicyService {
  private readonly apiClient = inject(ApiClient);

  list(leaveTypeId: string | null, includeInactive: boolean): Observable<LeavePolicy[]> {
    return this.apiClient.get<LeavePolicy[]>('/hr/leave-policies', { leaveTypeId: leaveTypeId ?? undefined, includeInactive });
  }

  create(request: LeavePolicyFormValue, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/leave-policies', request, idempotencyKey);
  }

  revise(previousPolicyId: string, request: LeavePolicyFormValue, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/leave-policies/${previousPolicyId}/revise`, { previousPolicyId, ...request }, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/leave-policies/${id}/active`, { isActive });
  }
}
