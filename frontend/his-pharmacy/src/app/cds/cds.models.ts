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
