import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  CreateRosterRequirementRequest,
  RosterConflict,
  RosterEntry,
  RosterEntryChangeLog,
  RosterPeriod,
  RosterRequirement,
} from './roster.models';

export interface AddRosterEntryRequest {
  employeeId: string | null;
  shiftId: string;
  entryDate: string;
  notes: string | null;
}

@Injectable({ providedIn: 'root' })
export class RosterRequirementService {
  private readonly apiClient = inject(ApiClient);

  list(orgUnitId: string | null, includeInactive: boolean): Observable<RosterRequirement[]> {
    return this.apiClient.get<RosterRequirement[]>('/hr/roster-requirements', { orgUnitId: orgUnitId ?? undefined, includeInactive });
  }

  create(request: CreateRosterRequirementRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>('/hr/roster-requirements', request, idempotencyKey);
  }

  setActive(id: string, isActive: boolean): Observable<void> {
    return this.apiClient.put<void>(`/hr/roster-requirements/${id}/active`, { isActive });
  }
}

@Injectable({ providedIn: 'root' })
export class RosterPeriodService {
  private readonly apiClient = inject(ApiClient);

  list(orgUnitId: string | null, status: string | null): Observable<RosterPeriod[]> {
    return this.apiClient.get<RosterPeriod[]>('/hr/roster-periods', { orgUnitId: orgUnitId ?? undefined, status: status ?? undefined });
  }

  getById(id: string): Observable<RosterPeriod> {
    return this.apiClient.get<RosterPeriod>(`/hr/roster-periods/${id}`);
  }

  create(orgUnitId: string, periodStart: string, periodEnd: string, idempotencyKey: string): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/hr/roster-periods', { orgUnitId, periodStart, periodEnd }, idempotencyKey);
  }

  submitForReview(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/roster-periods/${id}/submit-for-review`, {});
  }

  submitForApproval(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/roster-periods/${id}/submit-for-approval`, {});
  }

  sendBackToDraft(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/roster-periods/${id}/send-back-to-draft`, {});
  }

  publish(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/roster-periods/${id}/publish`, {});
  }

  lock(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/roster-periods/${id}/lock`, {});
  }

  close(id: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/roster-periods/${id}/close`, {});
  }

  listEntries(id: string): Observable<RosterEntry[]> {
    return this.apiClient.get<RosterEntry[]>(`/hr/roster-periods/${id}/entries`);
  }

  addEntry(id: string, request: AddRosterEntryRequest, idempotencyKey: string): Observable<string> {
    return this.apiClient.post<string>(`/hr/roster-periods/${id}/entries`, request, idempotencyKey);
  }

  reassignEntry(entryId: string, employeeId: string | null, reason: string | null): Observable<void> {
    return this.apiClient.put<void>(`/hr/roster-periods/entries/${entryId}/reassign`, { employeeId, reason });
  }

  removeEntry(entryId: string, reason: string | null): Observable<void> {
    const query = reason ? `?reason=${encodeURIComponent(reason)}` : '';
    return this.apiClient.delete<void>(`/hr/roster-periods/entries/${entryId}${query}`);
  }

  listEntryChangeLog(entryId: string): Observable<RosterEntryChangeLog[]> {
    return this.apiClient.get<RosterEntryChangeLog[]>(`/hr/roster-periods/entries/${entryId}/change-log`);
  }

  detectConflicts(id: string): Observable<number> {
    return this.apiClient.post<number>(`/hr/roster-periods/${id}/detect-conflicts`, {}, crypto.randomUUID());
  }

  listConflicts(id: string, includeResolved: boolean): Observable<RosterConflict[]> {
    return this.apiClient.get<RosterConflict[]>(`/hr/roster-periods/${id}/conflicts`, { includeResolved });
  }

  resolveConflict(conflictId: string): Observable<void> {
    return this.apiClient.put<void>(`/hr/roster-periods/conflicts/${conflictId}/resolve`, {});
  }
}
