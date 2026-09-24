import { VerificationIssueSeverity } from '../queue/queue.models';

/** The kinds of check a pharmacist is interrupted by (spec §17; HIS-087). */
export type CdsRuleKind =
  | 'Allergy'
  | 'Interaction'
  | 'DuplicateTherapy'
  | 'DoseRange'
  | 'Renal'
  | 'Age'
  | 'Pregnancy'
  | 'Route'
  | 'Monitoring'
  | 'Formulary'
  | 'Controlled'
  | 'LookAlike';

export interface CdsRule {
  id: string | null;
  facilityId: string | null;
  kind: CdsRuleKind;
  severity: VerificationIssueSeverity;
  isInterruptive: boolean;
  version: number;
  effectiveFrom: string;
  effectiveTo: string | null;
  source: string;
  notes: string | null;
  /** Where the rule in force came from: the facility's row, the enterprise's, or the built-in. */
  scopeSource: string;
}

/** One rule as it judged one verification, with the versions that explain it. */
export interface VerificationRuleEvaluation {
  id: string;
  kind: CdsRuleKind;
  ruleSource: string;
  ruleVersion: string | null;
  cdsRuleVersion: number | null;
  severity: VerificationIssueSeverity;
  wasInterruptive: boolean;
  wasOverridden: boolean;
}

export type ClarificationStatus = 'Open' | 'Answered' | 'Withdrawn';

export interface AllergyClarification {
  id: string;
  pharmacyOrderId: string;
  relatedAllergyId: string | null;
  allergen: string | null;
  question: string;
  status: ClarificationStatus;
  response: string | null;
  raisedAt: string;
  raisedByUserId: string;
  raisedByName: string;
  respondedAt: string | null;
  respondedByName: string | null;
}

export interface SaveCdsRuleRequest {
  kind: CdsRuleKind;
  severity: VerificationIssueSeverity;
  isInterruptive: boolean;
  facilityId?: string | null;
  source?: string;
  notes?: string | null;
}

// ---- Alert fatigue and demotion proposals (spec §17; HIS-123 built these, HIS-168 the screen) -----

/** One override reason's share of a rule kind's overrides. */
export interface OverrideReasonShare {
  reasonItemId: string | null;
  reasonName: string;
  count: number;
  share: number;
}

/**
 * One CDS rule kind's fatigue picture.
 *
 * <b>`severity` here is the four-value pharmacy scale</b> (`VerificationIssueSeverity`), not the EMR's
 * three-value one: the two are graded differently and do not map cleanly, and this is the scale a demotion
 * would actually change.
 */
export interface RuleFatigueRow {
  kind: CdsRuleKind;
  cdsRuleId: string | null;
  cdsRuleVersion: number | null;
  severity: VerificationIssueSeverity;
  isInterruptive: boolean;
  fireCount: number;
  overriddenCount: number;
  /** Null when there is nothing behind the kind. A measured zero and no data are different answers. */
  overrideRate: number | null;
  hasData: boolean;
  hasAlertStream: boolean;
  overrideReasons: OverrideReasonShare[];
  topReasonShare: number | null;
  proposesDemotion: boolean;
  /** The server's own words for why this row reads as it does. Shown, never re-derived. */
  explanation: string;
}

export interface AlertFatigueReport {
  fromDate: string;
  toDate: string;
  overrideRateThreshold: number;
  minimumFires: number;
  rulesWithData: number;
  rulesWithoutData: number;
  demotionCandidates: number;
  rows: RuleFatigueRow[];
}

export type CdsDemotionProposalStatus = 'Proposed' | 'Accepted' | 'Declined' | 'Withdrawn';

/**
 * A proposal that a rule kind be shown more quietly, with the evidence it was raised on.
 *
 * The numbers are the server's measurement at the moment of proposing, not anything typed into a form —
 * which is what makes the record checkable a year later.
 */
export interface CdsDemotionProposal {
  id: string;
  kind: CdsRuleKind;
  cdsRuleId: string | null;
  cdsRuleVersion: number | null;
  observedSeverity: VerificationIssueSeverity;
  observedInterruptive: boolean;
  proposedSeverity: VerificationIssueSeverity;
  proposedInterruptive: boolean;
  fromDate: string;
  toDate: string;
  fireCount: number;
  overriddenCount: number;
  overrideRate: number;
  topReasonShare: number | null;
  status: CdsDemotionProposalStatus;
  proposedByUserId: string;
  proposedByName: string;
  proposedAt: string;
  decidedByUserId: string | null;
  decidedByName: string | null;
  decidedAt: string | null;
  decisionNotes: string | null;
  resultingCdsRuleId: string | null;
}

/** Quietest first, so a proposal can only ever move down this list. */
export const SEVERITY_ORDER: VerificationIssueSeverity[] = [
  'Informational',
  'Monitor',
  'Significant',
  'Contraindicated',
];

/**
 * Whether the proposed presentation is genuinely quieter than the one in force — the same rule the
 * aggregate applies (`CdsDemotionProposal.IsQuieter`), so the form can say why it will be refused instead
 * of the server saying it after a round trip.
 *
 * <b>This is a mirror of a server rule, not a replacement for it.</b> The server still decides; this only
 * stops the page offering a proposal that cannot succeed.
 */
export function isQuieter(
  from: VerificationIssueSeverity,
  fromInterruptive: boolean,
  to: VerificationIssueSeverity,
  toInterruptive: boolean,
): boolean {
  const fromIndex = SEVERITY_ORDER.indexOf(from);
  const toIndex = SEVERITY_ORDER.indexOf(to);

  return toIndex < fromIndex || (toIndex === fromIndex && fromInterruptive && !toInterruptive);
}
