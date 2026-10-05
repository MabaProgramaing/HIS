import { MedicationAlternativeType } from '../formulary/formulary.models';

/** What a facility allows for one kind of substitution (spec §40; HIS-097). */
export type SubstitutionDecision = 'Allowed' | 'RequiresAcknowledgement' | 'Forbidden';

/** What a rule is written about. More specific beats less specific. */
export type SubstitutionRuleScope = 'Enterprise' | 'TherapeuticClass' | 'SubstitutionGroup' | 'Concept';

export type SubstitutionAcknowledgementStatus = 'Pending' | 'Acknowledged' | 'Declined';

export interface SubstitutionRule {
  id: string;
  facilityId: string | null;
  alternativeType: MedicationAlternativeType | null;
  scope: SubstitutionRuleScope;
  scopeEntityId: string | null;
  scopeName: string | null;
  decision: SubstitutionDecision;
  effectiveFrom: string;
  effectiveTo: string | null;
  approvedByUserId: string | null;
  approvedByName: string | null;
  approvedAt: string | null;
  notes: string | null;
  isActive: boolean;
}

export interface SubstitutionAcknowledgement {
  id: string;
  pharmacyOrderId: string;
  orderedConceptId: string;
  orderedName: string;
  proposedConceptId: string;
  proposedName: string;
  alternativeType: MedicationAlternativeType;
  patientId: string | null;
  patientName: string | null;
  status: SubstitutionAcknowledgementStatus;
  prescriberClarificationId: string | null;
  requestedAt: string;
  decidedAt: string | null;
  decisionNote: string | null;
  requestedByUserId: string;
}

export interface SaveSubstitutionRuleRequest {
  id?: string | null;
  scope: SubstitutionRuleScope;
  decision: SubstitutionDecision;
  effectiveFrom: string;
  facilityId?: string | null;
  alternativeType?: MedicationAlternativeType | null;
  scopeEntityId?: string | null;
  effectiveTo?: string | null;
  notes?: string | null;
}

export const SUBSTITUTION_DECISIONS: SubstitutionDecision[] = [
  'Allowed',
  'RequiresAcknowledgement',
  'Forbidden',
];

export const SUBSTITUTION_SCOPES: SubstitutionRuleScope[] = [
  'Enterprise',
  'TherapeuticClass',
  'SubstitutionGroup',
  'Concept',
];

/**
 * How specific a rule is — mirrors `SubstitutionPolicy.Specificity`, so the list is ordered the same
 * way the server resolves it and the rule at the top is the one that actually decides.
 */
export function specificity(rule: SubstitutionRule): number {
  const scopeRank = SUBSTITUTION_SCOPES.indexOf(rule.scope) + 1;
  return scopeRank * 2 + (rule.facilityId ? 1 : 0) + (rule.alternativeType ? 1 : 0);
}

/** A rule about a concept, group or class has to name one; the hospital-wide rule names nothing. */
export function scopeNeedsTarget(scope: SubstitutionRuleScope): boolean {
  return scope !== 'Enterprise';
}

/** Forbidden is the one a pharmacist has to notice before planning around it. */
export function decisionTone(decision: SubstitutionDecision): 'success' | 'warn' | 'danger' {
  switch (decision) {
    case 'Allowed':
      return 'success';
    case 'RequiresAcknowledgement':
      return 'warn';
    default:
      return 'danger';
  }
}

// ---- Therapeutic interchange protocols (spec §40) -------------------------------------------------

export type InterchangeConditionType = 'MinimumAgeYears' | 'MaximumAgeYears' | 'SameRouteOnly';

export const INTERCHANGE_CONDITION_TYPES: InterchangeConditionType[] = ['MinimumAgeYears', 'MaximumAgeYears', 'SameRouteOnly'];

/** The age conditions carry a number of years; "same route only" carries nothing. */
export function conditionNeedsValue(type: InterchangeConditionType): boolean {
  return type !== 'SameRouteOnly';
}

export interface InterchangeCondition {
  id: string;
  conditionType: InterchangeConditionType;
  numericValue: number | null;
  description: string;
  notes: string | null;
}

export interface InterchangeDoseMapping {
  id: string;
  orderedDose: number;
  orderedDoseUnitItemId: string;
  orderedDoseUnitName: string | null;
  alternativeDose: number;
  alternativeDoseUnitItemId: string;
  alternativeDoseUnitName: string | null;
  notes: string | null;
}

export interface InterchangeProtocol {
  medicationAlternativeId: string;
  orderedConceptId: string;
  orderedConceptName: string;
  alternativeConceptId: string;
  alternativeConceptName: string;
  rank: number;
  requiresPrescriberApproval: boolean;
  doseConversionFactor: number | null;
  notes: string | null;
  conditions: InterchangeCondition[];
  doseMappings: InterchangeDoseMapping[];
}

export interface SaveInterchangeProtocolRequest {
  medicationAlternativeId: string;
  doseConversionFactor: number | null;
  conditions: { conditionType: InterchangeConditionType; numericValue: number | null; notes: string | null }[];
  doseMappings: {
    orderedDose: number;
    orderedDoseUnitItemId: string;
    alternativeDose: number;
    alternativeDoseUnitItemId: string;
    notes: string | null;
  }[];
}

/** What the protocol makes of swapping this order for that medicine: the rule, the conditions, the dose. */
export interface InterchangeEvaluation {
  isApprovedInterchange: boolean;
  medicationAlternativeId: string | null;
  decision: SubstitutionDecision;
  isAcknowledged: boolean;
  unmetConditions: string[];
  orderedDose: number | null;
  orderedDoseUnitItemId: string | null;
  orderedDoseUnitName: string | null;
  mappedDose: number | null;
  mappedDoseUnitItemId: string | null;
  mappedDoseUnitName: string | null;
  interchangeDoseMappingId: string | null;
  mappedFromExplicitPair: boolean;
  message: string | null;
  canApplyWithoutCeremony: boolean;
}

export interface InterchangeApplication {
  id: string;
  pharmacyOrderId: string;
  orderedConceptName: string;
  dispensedConceptName: string;
  orderedDose: number | null;
  mappedDose: number | null;
  wasOutsideProtocol: boolean;
  outsideProtocolReason: string | null;
  reasonName: string | null;
  appliedByName: string | null;
  appliedAt: string;
}
