import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  AntimicrobialPolicy,
  AntimicrobialStopReason,
  RecordAntimicrobialCourseRequest,
  StewardshipDashboard,
  StewardshipWorklistRow,
} from './stewardship.models';

/**
 * Antimicrobial stewardship (spec §23; HIS-089): the rounds worklist, the courses behind it, the
 * utilization dashboard and the policy that decides which agents need approval.
 */
@Injectable({ providedIn: 'root' })
export class StewardshipService {
  private readonly apiClient = inject(ApiClient);

  worklist(wardId: string | null = null): Observable<StewardshipWorklistRow[]> {
    return this.apiClient.get<StewardshipWorklistRow[]>('/pharmacy/stewardship/worklist', {
      wardId: wardId ?? undefined,
    });
  }

  dashboard(days = 30): Observable<StewardshipDashboard> {
    return this.apiClient.get<StewardshipDashboard>('/pharmacy/stewardship/dashboard', { days });
  }

  recordCourse(request: RecordAntimicrobialCourseRequest): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>('/pharmacy/stewardship/courses', request);
  }

  stopCourse(courseId: string, reason: AntimicrobialStopReason, stopDate: string | null = null): Observable<{ id: string }> {
    return this.apiClient.post<{ id: string }>(`/pharmacy/stewardship/courses/${courseId}/stop`, { reason, stopDate });
  }

  policy(facilityId: string | null = null): Observable<AntimicrobialPolicy> {
    return this.apiClient.get<AntimicrobialPolicy>('/pharmacy/stewardship/policy', {
      facilityId: facilityId ?? undefined,
    });
  }

  savePolicy(policy: Omit<AntimicrobialPolicy, 'id' | 'scopeSource'>): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/stewardship/policy', policy);
  }
}
