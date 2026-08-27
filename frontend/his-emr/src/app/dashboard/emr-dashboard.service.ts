import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export interface EncounterTrendPoint {
  date: string;
  count: number;
}

export interface EncounterTrend {
  points: EncounterTrendPoint[];
}

export interface EmrDashboard {
  totalActivePatients: number;
  encountersInProgress: number;
  encountersStartedToday: number;
  unacknowledgedCriticalLabs: number;
  activeClinicalAlerts: number;
  pendingReferrals: number;
  currentInpatients: number;
  pendingConsultations: number;
  unsignedNotes: number;
  draftDischargeSummaries: number;
  medicationsDue: number;
  medicationsOverdue: number;
}

@Injectable({ providedIn: 'root' })
export class EmrDashboardService {
  private readonly apiClient = inject(ApiClient);

  get(): Observable<EmrDashboard> {
    return this.apiClient.get<EmrDashboard>('/emr/dashboard');
  }

  getEncounterTrend(daysBack = 14): Observable<EncounterTrend> {
    return this.apiClient.get<EncounterTrend>('/emr/dashboard/encounter-trend', { daysBack });
  }
}
