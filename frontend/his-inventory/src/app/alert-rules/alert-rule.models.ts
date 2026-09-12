/** One statement of who is told when an inventory event happens. A null facility means group-wide. */
export interface InventoryAlertRule {
  id: string;
  eventType: string;
  eventTitle: string;
  facilityId: string | null;
  facilityName: string | null;
  facilityArabicName: string | null;
  recipientRoleId: string;
  recipientRoleName: string;
  isActive: boolean;
  createdAt: string;
}

export interface AlertEventType {
  eventType: string;
  title: string;
}

export interface AlertRoleOption {
  id: string;
  name: string;
}

export interface AlertFacilityOption {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
}

/** What the create dialog may offer: alertable events, roles, facilities. */
export interface AlertRuleCatalog {
  eventTypes: AlertEventType[];
  roles: AlertRoleOption[];
  facilities: AlertFacilityOption[];
}

export interface CreateAlertRuleRequest {
  eventType: string;
  recipientRoleId: string;
  facilityId: string | null;
}
