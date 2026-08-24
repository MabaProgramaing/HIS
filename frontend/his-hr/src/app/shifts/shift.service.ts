import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import { CreateShiftRequest, EmployeeShiftAssignment, Shift } from './shift.models';

export interface AssignEmployeeShiftRequest {
  employeeId: string;
  shiftId: string;
  effectiveFrom: string;
}

@Injectable({ providedIn: 'root' })
export class ShiftService {
  private readonly apiClient = inject(ApiClient);

  listShifts(facilityId: string | null, includeInactive: boolean): Observable<Shift[]> {
    return this.apiClient.get<Shift[]>('/hr/shifts', { facilityId: facilityId ?? undefined, includeInactive });
  }

  createShift(request: CreateShiftRequest, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/shifts', request, idempotencyKey);
  }

  setShiftActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/shifts/${id}/active`, { isActive });
  }

  listEmployeeShiftAssignments(employeeId: string): Observable<EmployeeShiftAssignment[]> {
    return this.apiClient.get<EmployeeShiftAssignment[]>('/hr/employee-shift-assignments', { employeeId });
  }

  assignEmployeeShift(request: AssignEmployeeShiftRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/employee-shift-assignments', request, idempotencyKey);
  }
}
