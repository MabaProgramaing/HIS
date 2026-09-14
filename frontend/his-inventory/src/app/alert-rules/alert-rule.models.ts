/** One statement of who is told when an inventory event happens. A null facility means group-wide. */
export interface InventoryAlertRule {
  id: string;
  eventType: string;
  eventTitle: string;
  /** Which module the event belongs to: Inventory or Pharmacy (HIS-057). */
  module: AlertModule;
  facilityId: string | null;
  facilityName: string | null;
  facilityArabicName: string | null;
  recipientRoleId: string;
  recipientRoleName: string;
  isActive: boolean;
  createdAt: string;
}

export type AlertModule = 'Inventory' | 'Pharmacy';

export interface AlertEventType {
  eventType: string;
  title: string;
  module: AlertModule;
}

/** The catalogue as the pickers show it: one group per module, in catalogue order. */
export interface AlertEventGroup {
  module: AlertModule;
  label: string;
  items: AlertEventType[];
}

export function groupEventTypes(eventTypes: AlertEventType[], labelFor: (module: AlertModule) => string): AlertEventGroup[] {
  const groups: AlertEventGroup[] = [];

  for (const eventType of eventTypes) {
    let group = groups.find((g) => g.module === eventType.module);
    if (!group) {
      group = { module: eventType.module, label: labelFor(eventType.module), items: [] };
      groups.push(group);
    }
    group.items.push(eventType);
  }

  return groups;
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
