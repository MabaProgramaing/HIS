import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { OnCallActivation, OnCallAssignment } from './on-call.models';

export interface CreateOnCallAssignmentRequest {
  employeeId: string;
  orgUnitId: string;
  type: number;
  scheduledStart: string;
  scheduledEnd: string;
  priority: number;
  backupEmployeeId: string | null;
}

@Injectable({ providedIn: 'root' })
export class OnCallService {
  private readonly apiClient = inject(ApiClient);

  listAssignments(employeeId: string | null, orgUnitId: string | null, dateFrom: string, dateTo: string): Observable<OnCallAssignment[]> {
    return this.apiClient.get<OnCallAssignment[]>('/hr/on-call/assignments', {
      employeeId: employeeId ?? undefined,
      orgUnitId: orgUnitId ?? undefined,
      dateFrom,
      dateTo,
    });
  }

  createAssignment(request: CreateOnCallAssignmentRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/on-call/assignments', request, idempotencyKey);
  }

  listActivations(assignmentId: string): Observable<OnCallActivation[]> {
    return this.apiClient.get<OnCallActivation[]>(`/hr/on-call/assignments/${assignmentId}/activations`);
  }

  createActivation(assignmentId: string, callTime: string, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/on-call/assignments/${assignmentId}/activations`, { callTime }, idempotencyKey);
  }

  recordResponse(activationId: string, responseTime: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/on-call/activations/${activationId}/response`, { responseTime });
  }

  recordArrival(activationId: string, arrivalTime: string, workDurationMinutes: number | null, allowance: number | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/on-call/activations/${activationId}/arrival`, { arrivalTime, workDurationMinutes, allowance });
  }
}
