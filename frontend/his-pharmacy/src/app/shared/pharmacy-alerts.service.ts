import { Injectable, inject } from '@angular/core';
import { ApiClient } from '@greenland/his-shared';
import { Observable } from 'rxjs';

/** The four pharmacy events the shared alert rules can route to a person (HIS-057). */
export const PHARMACY_ALERT_EVENTS = {
  recallFollowUpCreated: 'Pharmacy.Recall.FollowUpCreated.v1',
  restrictedAntimicrobialRequested: 'Pharmacy.Order.RestrictedAntimicrobialRequested.v1',
  shortageDeclared: 'Pharmacy.Shortage.Declared.v1',
  controlledDrugDiscrepancyOpened: 'Pharmacy.ControlledDrug.DiscrepancyOpened.v1',
} as const;

export type PharmacyAlertEvent = (typeof PHARMACY_ALERT_EVENTS)[keyof typeof PHARMACY_ALERT_EVENTS];

export interface AlertRecipientRole {
  roleId: string;
  roleName: string;
  activeMemberCount: number;
}

export interface AlertRecipients {
  eventType: string;
  title: string;
  facilityId: string | null;
  /** True when a site-specific rule applied instead of the group-wide default. */
  isFacilityOverride: boolean;
  roles: AlertRecipientRole[];
  activeRecipientCount: number;
}

@Injectable({ providedIn: 'root' })
export class PharmacyAlertsService {
  private readonly apiClient = inject(ApiClient);

  /** Who an alertable pharmacy event reaches, at the facility of a pharmacy location or group-wide. */
  recipients(eventType: PharmacyAlertEvent, pharmacyLocationId: string | null = null): Observable<AlertRecipients> {
    return this.apiClient.get<AlertRecipients>('/pharmacy/alerts/recipients', {
      eventType,
      pharmacyLocationId: pharmacyLocationId ?? undefined,
    });
  }
}
