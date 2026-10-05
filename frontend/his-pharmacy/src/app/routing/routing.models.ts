import { OrderPriority } from '../queue/queue.models';

/** The encounter kinds a routing rule can key on (spec §4; HIS-091). */
export type EncounterTypeCode = 'Outpatient' | 'Inpatient' | 'Emergency' | 'DayCase' | 'Telemedicine' | 'HomeCare';

/**
 * The class of medicine a rule is about. Deliberately the classes a location is already gated on,
 * so the rule and the flag cannot disagree about what a location may hold.
 */
export type RoutedMedicationClass =
  | 'Any'
  | 'Controlled'
  | 'Hazardous'
  | 'Compounded'
  | 'HighAlert'
  | 'RestrictedAntimicrobial';

export type AfterHoursAction = 'Verification' | 'Dispense' | 'ControlledRegisterWrite' | 'Other';

export interface RoutingRule {
  id: string;
  facilityId: string | null;
  sequence: number;
  name: string;
  encounterType: EncounterTypeCode | null;
  priority: OrderPriority | null;
  medicationClass: RoutedMedicationClass;
  wardId: string | null;
  wardName: string | null;
  targetPharmacyLocationId: string;
  targetPharmacyLocationName: string | null;
  requiresTargetOpen: boolean;
  isActive: boolean;
  notes: string | null;
}

export interface SaveRoutingRuleRequest {
  id?: string | null;
  sequence: number;
  name: string;
  targetPharmacyLocationId: string;
  facilityId?: string | null;
  encounterType?: EncounterTypeCode | null;
  priority?: OrderPriority | null;
  medicationClass?: RoutedMedicationClass;
  wardId?: string | null;
  requiresTargetOpen?: boolean;
  notes?: string | null;
}

/** What the engine decided, and why, in the words a pharmacist reads on the order. */
export interface RoutingOutcome {
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  routingRuleId: string | null;
  routingRuleName: string | null;
  reason: string;
  wasAfterHoursFallback: boolean;
}

export interface TestRoutingRequest {
  encounterType?: EncounterTypeCode | null;
  priority?: OrderPriority;
  medicationConceptId?: string | null;
  wardId?: string | null;
  facilityId?: string | null;
  at?: string | null;
}

export interface AfterHoursEvent {
  id: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string | null;
  action: AfterHoursAction;
  userId: string;
  userName: string;
  occurredAt: string;
  pharmacyOrderId: string | null;
  medicationDisplay: string | null;
  patientId: string | null;
  patientName: string | null;
  overrideReasonItemId: string | null;
  overrideReasonName: string | null;
  hoursSummary: string | null;
  notes: string | null;
}

/**
 * How a rule reads as one sentence. The editor shows this beside each row so somebody scanning the
 * list can see what a rule does without opening it — a table of six nullable columns is a table
 * nobody reads.
 */
export function describeRule(rule: RoutingRule): string {
  const conditions: string[] = [];

  if (rule.encounterType) {
    conditions.push(rule.encounterType);
  }

  if (rule.priority) {
    conditions.push(rule.priority);
  }

  if (rule.medicationClass !== 'Any') {
    conditions.push(rule.medicationClass);
  }

  if (rule.wardName) {
    conditions.push(rule.wardName);
  }

  const when = conditions.length ? conditions.join(' + ') : 'anything';

  return `${when} → ${rule.targetPharmacyLocationName ?? 'a location'}`;
}

/**
 * Whether a location may hold a class of medicine -- the same three flags the server checks when a
 * rule is saved and the engine checks when it routes. The other classes are not location-gated.
 */
export function targetHoldsClass(
  location: { allowsControlledDrugs: boolean; allowsHazardous: boolean; allowsCompounding: boolean },
  medicationClass: RoutedMedicationClass,
): boolean {
  switch (medicationClass) {
    case 'Controlled':
      return location.allowsControlledDrugs;
    case 'Hazardous':
      return location.allowsHazardous;
    case 'Compounded':
      return location.allowsCompounding;
    default:
      return true;
  }
}

/** Green when a location took its own orders, amber when its fallback did, grey when nothing matched. */
export function outcomeTone(outcome: RoutingOutcome | null): 'success' | 'warn' | 'secondary' {
  if (!outcome?.pharmacyLocationId) {
    return 'secondary';
  }

  return outcome.wasAfterHoursFallback ? 'warn' : 'success';
}
