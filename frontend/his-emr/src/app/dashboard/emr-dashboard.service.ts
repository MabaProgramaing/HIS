import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

export interface EmrDashboard {
  totalActivePatients: number;
  encountersInProgress: number;
  encountersStartedToday: number;
  unacknowledgedCriticalLabs: number;
  activeClinicalAlerts: number;
  pendingReferrals: number;
}

@Injectable({ providedIn: 'root' })
export class EmrDashboardService {
  private readonly apiClient = inject(ApiClient);

  get(): Observable<EmrDashboard> {
    return this.apiClient.get<EmrDashboard>('/emr/dashboard');
  }
}
