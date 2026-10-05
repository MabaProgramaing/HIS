import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';
import {
  HighAlertMedicationClass,
  HighAlertOverride,
  HighAlertPolicy,
  LasaAdvisory,
  LasaGroup,
  SaveLasaGroupRequest,
} from './high-alert.models';

/**
 * High-alert and look-alike governance (spec §21; HIS-086): which medicines are confusable, how
 * each is written where that was approved, what has to happen before one leaves the counter, and
 * every time somebody went without it.
 */
@Injectable({ providedIn: 'root' })
export class HighAlertService {
  private readonly apiClient = inject(ApiClient);

  policies(facilityId: string | null = null): Observable<HighAlertPolicy[]> {
    return this.apiClient.get<HighAlertPolicy[]>('/pharmacy/high-alert/policies', {
      facilityId: facilityId ?? undefined,
    });
  }

  savePolicy(policy: Omit<HighAlertPolicy, 'id' | 'source'>): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/high-alert/policies', policy);
  }

  lasaGroups(options: { facilityId?: string | null; approvedOnly?: boolean } = {}): Observable<LasaGroup[]> {
    return this.apiClient.get<LasaGroup[]>('/pharmacy/high-alert/lasa-groups', {
      facilityId: options.facilityId ?? undefined,
      approvedOnly: options.approvedOnly ?? undefined,
    });
  }

  saveLasaGroup(request: SaveLasaGroupRequest): Observable<{ id: string }> {
    return this.apiClient.put<{ id: string }>('/pharmacy/high-alert/lasa-groups', request);
  }

  retireLasaGroup(id: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/high-alert/lasa-groups/${id}/retire`, {});
  }

  approveLasaGroup(id: string): Observable<void> {
    return this.apiClient.post<void>(`/pharmacy/high-alert/lasa-groups/${id}/approve`, {});
  }

  /** One call for a whole page of search results; a per-row round trip would make an autocomplete unusable. */
  advisories(medicationConceptIds: string[], facilityId: string | null = null): Observable<LasaAdvisory[]> {
    return this.apiClient.post<LasaAdvisory[]>('/pharmacy/high-alert/lasa-advisories', {
      medicationConceptIds,
      facilityId,
    });
  }

  overrides(
    options: {
      from?: string | null;
      to?: string | null;
      pharmacyLocationId?: string | null;
      medicationClass?: HighAlertMedicationClass | null;
    } = {},
  ): Observable<HighAlertOverride[]> {
    return this.apiClient.get<HighAlertOverride[]>('/pharmacy/high-alert/overrides', {
      from: options.from ?? undefined,
      to: options.to ?? undefined,
      pharmacyLocationId: options.pharmacyLocationId ?? undefined,
      medicationClass: options.medicationClass ?? undefined,
    });
  }
}
