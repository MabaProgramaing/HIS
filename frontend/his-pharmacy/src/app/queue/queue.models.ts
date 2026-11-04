import { ParameterRiskClass, RenalFunctionMethod } from '../dose-safety/dose-safety.models';
import { MedicationAlternativeType } from '../formulary/formulary.models';
import { FormularyStatus } from '../medications/medication.models';

export type OrderPriority = 'Routine' | 'Urgent' | 'Stat';

export type MedicationRoute =
  | 'Oral'
  | 'Intravenous'
  | 'Intramuscular'
  | 'Subcutaneous'
  | 'Topical'
  | 'Inhalation'
  | 'Rectal'
  | 'Ophthalmic'
  | 'Otic'
  | 'Nasal'
  | 'Other';

export type PharmacyOrderStatus =
  | 'Received'
  | 'UnderReview'
  | 'WaitingForClarification'
  | 'ReadyForPreparation'
  | 'Prepared'
  | 'ReadyForPickup'
  | 'PartiallyDispensed'
  | 'Dispensed'
  | 'Rejected'
  | 'OnHold'
  | 'Cancelled'
  /** Replaced by a later version of the same clinical order (HIS-082). History, never worklist. */
  | 'Superseded'
  /** Stopped by the prescriber (HIS-082). Keeps what it dispensed; nothing more may go out. */
  | 'Discontinued';

/** What the prescriber changed between one version of an order and the next (spec §15; HIS-082). */
export interface PharmacyOrderAmendment {
  previousPharmacyOrderId: string;
  previousVersion: number;
  medicationChanged: boolean;
  doseChanged: boolean;
  routeChanged: boolean;
  frequencyChanged: boolean;
  scheduleChanged: boolean;
  previousMedicationDisplay: string;
  previousDoseDisplay: string | null;
  previousRoute: string;
  previousFrequencyDisplay: string | null;
  previousStartDate: string;
  previousEndDate: string | null;
  previousDispensedQuantity: number;
  reason: string | null;
  isEmpty: boolean;
}

/** One version of a clinical order as pharmacy saw it, for the history panel (HIS-082). */
export interface PharmacyOrderVersion {
  id: string;
  orderVersion: number;
  isCurrentVersion: boolean;
  status: PharmacyOrderStatus;
  medicationDisplay: string;
  doseDisplay: string | null;
  route: string;
  frequencyDisplay: string | null;
  startDate: string;
  endDate: string | null;
  dispensedQuantity: number;
  dispenseCount: number;
  receivedAt: string;
  statusChangedAt: string;
  amendmentReason: string | null;
  supersedesPharmacyOrderId: string | null;
  isVerified: boolean;
  amendment: PharmacyOrderAmendment | null;
}

export interface PharmacyQueueItem {
  id: string;
  medicationOrderId: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  encounterId: string;
  medicationConceptId: string | null;
  medicationDisplay: string;
  doseDisplay: string | null;
  route: MedicationRoute;
  frequencyDisplay: string | null;
  startDate: string;
  endDate: string | null;
  priority: OrderPriority;
  status: PharmacyOrderStatus;
  orderVersion: number;
  receivedAt: string;
  requestedQuantity: number | null;
  dispensedQuantity: number;
  remainingQuantity: number | null;
  /** The Inventory hold placed at verification (HIS-074), while it lives. */
  stockReservationId: string | null;
  reservedStockQuantity: number | null;
  /** A dispense of this order that Inventory refused and that awaits "Retry issue" (HIS-075). */
  stockIssuePendingDispenseId: string | null;
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  isControlled: boolean;
  isHighAlert: boolean;
  formularyStatus: FormularyStatus | null;
  requiresFormularyApproval: boolean;
  isVerifiedForCurrentVersion: boolean;
  openClarificationCount: number;
  instructions: string | null;
  /** The version this one replaced, and what the prescriber changed (HIS-082). */
  supersedesPharmacyOrderId: string | null;
  amendmentReason: string | null;
  amendment: PharmacyOrderAmendment | null;
}

export type VerificationOutcome =
  | 'Verified'
  | 'VerifiedWithIntervention'
  | 'ClarificationRequired'
  | 'NotVerified'
  | 'OnHold';

export type VerificationIssueType =
  | 'Allergy'
  | 'DrugInteraction'
  | 'DuplicateTherapy'
  | 'DoseOutOfRange'
  | 'RouteMismatch'
  | 'FrequencyConcern'
  | 'RenalAdjustment'
  | 'HepaticAdjustment'
  | 'PediatricDosing'
  | 'PregnancyOrLactation'
  | 'FormularyRestriction'
  | 'NonFormulary'
  | 'ControlledSubstance'
  | 'HighAlertMedication'
  | 'LasaRisk'
  | 'AntimicrobialStewardship'
  | 'MonitoringRequired'
  | 'IncompatibilityOrStability'
  | 'ProductUnavailable'
  | 'Other';

export type VerificationIssueSeverity = 'Informational' | 'Monitor' | 'Significant' | 'Contraindicated';

export type ClarificationStatus = 'Open' | 'Answered' | 'Withdrawn';

export interface VerificationIssue {
  id: string;
  issueType: VerificationIssueType;
  severity: VerificationIssueSeverity;
  detail: string | null;
  relatedMedicationConceptId: string | null;
  relatedMedicationName: string | null;
  ruleSource: string | null;
  ruleVersion: string | null;
  isOverridden: boolean;
  requiresOverrideReason: boolean;
  overrideReasonItemId: string | null;
  overrideReasonName: string | null;
  overrideNotes: string | null;
  overriddenAt: string | null;
}

export interface PharmacyVerification {
  id: string;
  pharmacyOrderId: string;
  orderVersion: number;
  pharmacistUserId: string;
  pharmacistName: string;
  outcome: VerificationOutcome;
  verifiedAt: string;
  notes: string | null;
  decisionSupportDegraded: boolean;
  appliesToCurrentOrderVersion: boolean;
  issues: VerificationIssue[];
}

export interface PrescriberClarification {
  id: string;
  pharmacyOrderId: string;
  orderVersion: number;
  issueType: VerificationIssueType;
  question: string;
  raisedByUserId: string;
  raisedByName: string;
  raisedAt: string;
  prescriberUserId: string | null;
  status: ClarificationStatus;
  response: string | null;
  respondedAt: string | null;
}

export type AntimicrobialRestrictionLevel =
  | 'NotAntimicrobial'
  | 'Unrestricted'
  | 'Monitored'
  | 'Restricted'
  | 'ApprovalRequired';

/** An alert the EMR knowledge base already raised, mapped to pharmacy's finding vocabulary. */
export interface DecisionSupportFinding {
  clinicalAlertId: string;
  issueType: VerificationIssueType;
  severity: VerificationIssueSeverity;
  message: string;
  recommendation: string | null;
  ruleSource: string;
  ruleVersion: string;
  alreadyOverridden: boolean;
}

export interface VerificationContext {
  pharmacyOrderId: string;
  orderVersion: number;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  dateOfBirth: string | null;
  medicationDisplay: string;
  medicationConceptId: string | null;
  isControlled: boolean;
  isHighAlert: boolean;
  isHazardous: boolean;
  requiresRenalAdjustment: boolean;
  requiresHepaticAdjustment: boolean;
  lasaGroupItemId: string | null;
  lasaSiblings: string[];
  antimicrobialLevel: AntimicrobialRestrictionLevel;
  formularyStatus: FormularyStatus | null;
  requiresFormularyApproval: boolean;
  activeAllergies: string[];
  otherActiveMedications: string[];
  decisionSupportFindings: DecisionSupportFinding[];
  decisionSupportUnavailable: boolean;
  latestVerification: PharmacyVerification | null;
  openClarifications: PrescriberClarification[];
  /** Weight, renal and hepatic function with their ages, and whether any the order needs is missing or stale (HIS-055). */
  patientParameters: PatientParameters;
}

export type ParameterKind = 'Weight' | 'Height' | 'Creatinine' | 'HepaticFunction';

export type { ParameterRiskClass, RenalFunctionMethod };

export type ParameterFreshness = 'Fresh' | 'Stale' | 'Missing';

export interface PatientParameter {
  kind: ParameterKind;
  value: number | null;
  unit: string | null;
  source: string | null;
  measuredAt: string | null;
  maxAgeDays: number;
  freshness: ParameterFreshness;
  required: boolean;
}

export interface HepaticFlag {
  testName: string;
  value: number | null;
  unit: string | null;
  resultedAt: string | null;
  isAbnormal: boolean;
}

export interface ParameterMaxAgePolicy {
  weightAdultDays: number;
  weightPaediatricDays: number;
  creatinineDays: number;
  hepaticDays: number;
  paediatricUnderYears: number;
}

export interface PatientParameters {
  ageYears: number | null;
  isPaediatric: boolean;
  biologicalSex: string | null;
  weightKg: number | null;
  heightCm: number | null;
  bodySurfaceAreaM2: number | null;
  estimatedCreatinineClearanceMlMin: number | null;
  parameters: PatientParameter[];
  hepaticFlags: HepaticFlag[];
  verificationBlocked: boolean;
  blockingReasons: string[];
  policy: ParameterMaxAgePolicy;
  /** Which equation produced the estimate (HIS-088); the number is never shown without it. */
  renalMethod?: RenalFunctionMethod;
  renalMethodVersion?: string | null;
  serumCreatinineMgDl?: number | null;
  reportedClearanceMlMin?: number | null;
  riskClass?: ParameterRiskClass;
  /** False means this class refuses a stale parameter outright: no override is offered. */
  staleOverrideAllowed?: boolean;
}

export interface VerificationIssueInput {
  issueType: VerificationIssueType;
  severity: VerificationIssueSeverity;
  detail: string | null;
  relatedMedicationConceptId: string | null;
  override: boolean;
  overrideReasonItemId: string | null;
  overrideNotes: string | null;
}

export interface VerifyOrderRequest {
  pharmacyOrderId: string;
  orderVersion: number;
  outcome: VerificationOutcome;
  notes: string | null;
  decisionSupportDegraded: boolean;
  issues: VerificationIssueInput[];
  /** Verify although a required patient parameter is missing or stale: needs the override permission and a reason. */
  overrideStaleParameters?: boolean;
  staleParameterOverrideReason?: string | null;
}

export type DispenseStatus =
  | 'Draft'
  | 'PendingStockCommit'
  | 'FailedStockCommit'
  | 'Finalized'
  | 'PartiallyFinalized'
  | 'Cancelled'
  | 'Reversed'
  /** Inventory refused a line; the attempt is on record and "Retry issue" re-sends the rest (HIS-075). */
  | 'StockIssuePending';

export interface DispensableLot {
  stockLotId: string;
  lotNumber: string;
  expiryDate: string | null;
  availableQuantity: number;
  isFefoSuggestion: boolean;
}

export type LotSelectionRule = 'Fefo' | 'Fifo' | 'SpecificLotRequired';

export type LotBlockReason = 'None' | 'RemainingShelfLifeTooShort';

/** One candidate lot with the policy applied (spec §10; HIS-073). */
export interface LotSuggestion {
  stockLotId: string;
  lotNumber: string;
  expiryDate: string | null;
  receivedAt: string;
  manufacturerId: string | null;
  manufacturerName: string | null;
  availableQuantity: number;
  availableDispensingUnits: number;
  rank: number;
  isSuggested: boolean;
  isEligible: boolean;
  blockReason: LotBlockReason;
  remainingShelfLifeDays: number | null;
}

export interface LotSuggestions {
  medicationProductId: string;
  pharmacyLocationId: string;
  rule: LotSelectionRule;
  treatmentDurationDays: number | null;
  shelfLifeMarginDays: number;
  requiredShelfLifeDays: number;
  allowLotOverride: boolean;
  allowShortShelfLifeOverride: boolean;
  suggestedStockLotId: string | null;
  lots: LotSuggestion[];
}

/** When a verified order holds its stock (spec §8.1; HIS-074). */
export interface ReservationPolicy {
  id: string | null;
  facilityId: string | null;
  reserveControlled: boolean;
  reserveHighAlert: boolean;
  reserveHighCost: boolean;
  highCostUnitThreshold: number | null;
  reserveAllByDefault: boolean;
  reservationTtlHours: number;
  source: 'Facility' | 'Enterprise' | 'BuiltIn';
}

export interface LotSelectionPolicy {
  id: string | null;
  facilityId: string | null;
  shelfLifeMarginDays: number;
  allowLotOverride: boolean;
  allowShortShelfLifeOverride: boolean;
  source: 'Facility' | 'Enterprise' | 'BuiltIn';
}

export interface DispenseLine {
  id: string;
  medicationConceptId: string;
  medicationName: string;
  medicationProductId: string;
  productBrandName: string;
  inventoryItemId: string;
  quantity: number;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  inventoryTransactionId: string | null;
  isLotOverride: boolean;
  /** The medication that was ordered, when this line dispensed a governed alternative instead. */
  substitutedForMedicationConceptId: string | null;
  substitutionType: MedicationAlternativeType | null;
  substitutionReasonItemId: string | null;
  isSubstitution: boolean;
}

export interface Dispense {
  id: string;
  number: string;
  pharmacyOrderId: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  status: DispenseStatus;
  dispensedByUserId: string;
  dispensedByName: string;
  checkedByUserId: string | null;
  checkedByName: string | null;
  finalizedAt: string | null;
  notes: string | null;
  stockCommitError: string | null;
  stockIssueAttemptCount: number;
  lastStockIssueAttemptAt: string | null;
  reversalOfDispenseId: string | null;
  reversedAt: string | null;
  reversedByUserId: string | null;
  reversedByName: string | null;
  reversalWitnessUserId: string | null;
  reversalWitnessName: string | null;
  reversalReason: string | null;
  deliveredAt: string | null;
  receivedByUserId: string | null;
  receivedByName: string | null;
  lines: DispenseLine[];
}

/** Reverse a finalized dispense as a correction (HIS-056): a reason always, a witness when any line is controlled. */
export interface ReverseDispenseRequest {
  reason: string;
  witnessUserId: string | null;
}

export interface DispenseReversalLine {
  dispenseLineId: string;
  inventoryItemId: string;
  quantity: number;
  stockLotId: string | null;
  issueInventoryTransactionId: string | null;
  reversalInventoryTransactionId: string;
}

export interface DispenseReversal {
  dispenseId: string;
  number: string;
  reversedAt: string;
  reversedByUserId: string;
  witnessUserId: string | null;
  reason: string;
  restoredQuantity: number;
  controlledEntriesPosted: number;
  lines: DispenseReversalLine[];
}

export type InterventionType =
  | 'DoseAdjustment'
  | 'RenalAdjustment'
  | 'HepaticAdjustment'
  | 'DrugInteraction'
  | 'Allergy'
  | 'DuplicateTherapy'
  | 'TherapeuticSubstitution'
  | 'FormularyIssue'
  | 'AntimicrobialStewardship'
  | 'RouteOptimization'
  | 'DurationOfTherapy'
  | 'MonitoringRecommendation'
  | 'Adherence'
  | 'MedicationReconciliation'
  | 'IvToOralSwitch'
  | 'Other';

export type InterventionOutcome =
  | 'Pending'
  | 'Accepted'
  | 'AcceptedWithModification'
  | 'Rejected'
  | 'NotApplicable'
  | 'Withdrawn';

export interface Intervention {
  id: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  encounterId: string | null;
  pharmacyOrderId: string | null;
  medicationDisplay: string | null;
  medicationConceptId: string | null;
  medicationName: string | null;
  interventionType: InterventionType;
  severity: VerificationIssueSeverity;
  recommendation: string;
  pharmacistUserId: string;
  pharmacistName: string;
  raisedAt: string;
  prescriberUserId: string | null;
  prescriberName: string | null;
  outcome: InterventionOutcome;
  prescriberResponse: string | null;
  respondedAt: string | null;
  notes: string | null;
}

export interface InterventionTypeCount {
  interventionType: InterventionType;
  count: number;
  accepted: number;
}

export interface InterventionStatistics {
  total: number;
  pending: number;
  accepted: number;
  rejected: number;
  decided: number;
  /** Null when nothing has been decided yet -- an empty denominator is not a zero percent. */
  acceptanceRate: number | null;
  byType: InterventionTypeCount[];
}

export interface RecordInterventionRequest {
  patientId: string;
  interventionType: InterventionType;
  severity: VerificationIssueSeverity;
  recommendation: string;
  encounterId: string | null;
  pharmacyOrderId: string | null;
  medicationConceptId: string | null;
  notes: string | null;
}

export interface FinalizeDispenseRequest {
  pharmacyOrderId: string;
  pharmacyLocationId: string;
  lines: {
    medicationProductId: string;
    quantity: number;
    stockLotId: string | null;
    lotOverrideReasonItemId: string | null;
    lotOverrideComment?: string | null;
    substitutionReasonItemId?: string | null;
    substitutionApprovedByUserId?: string | null;
  }[];
  checkedByUserId: string | null;
  notes: string | null;
}

export type ReturnDisposition = 'Restock' | 'Waste' | 'Quarantine';

export type PharmacyReturnStatus = 'Draft' | 'PendingStockCommit' | 'FailedStockCommit' | 'Completed' | 'Cancelled';

/** A dispense line with quantity still outstanding, and whether it may go back on the shelf. */
/**
 * Why a returned quantity may not go back on the shelf (spec §28; HIS-093). Coded rather than a
 * sentence, because "how much did we waste last quarter and why" is a question the pharmacy answers
 * to its own management.
 */
export type ReturnIneligibilityReason =
  | 'Expired'
  | 'RecallBlocked'
  | 'ProductNotReturnable'
  | 'PackagingNotIntact'
  | 'ColdChainExceeded'
  | 'PatientSpecificPreparation'
  | 'ControlledSubstance'
  | 'OutsideReturnWindow';

export interface ReturnableLine {
  dispenseLineId: string;
  dispenseId: string;
  dispenseNumber: string;
  medicationConceptId: string;
  medicationName: string;
  medicationProductId: string;
  productBrandName: string;
  dispensedQuantity: number;
  alreadyReturnedQuantity: number;
  returnableQuantity: number;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  isControlled: boolean;
  isExpired: boolean;
  canRestock: boolean;
  restockBlockedReason: string | null;
  /** What the facility's return policy proposes for this line (spec §28; HIS-093). */
  proposedDisposition?: ReturnDisposition;
  /** Every reason it is not a restock, not only the first. */
  ineligibilityReasons?: ReturnIneligibilityReason[];
}

export interface PharmacyReturnLine {
  id: string;
  dispenseLineId: string;
  medicationConceptId: string;
  medicationName: string;
  quantity: number;
  disposition: ReturnDisposition;
  dispositionReasonItemId: string | null;
  dispositionReasonName: string | null;
  lotNumber: string | null;
  inventoryTransactionId: string | null;
  notes: string | null;
}

export interface PharmacyReturn {
  id: string;
  number: string;
  dispenseId: string;
  dispenseNumber: string;
  pharmacyOrderId: string;
  patientId: string;
  patientName: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  status: PharmacyReturnStatus;
  receivedByUserId: string;
  receivedByName: string;
  witnessUserId: string | null;
  witnessName: string | null;
  reasonItemId: string | null;
  reasonName: string | null;
  notes: string | null;
  returnedAt: string;
  completedAt: string | null;
  stockCommitError: string | null;
  lines: PharmacyReturnLine[];
}

export interface RecordReturnRequest {
  dispenseId: string;
  lines: {
    dispenseLineId: string;
    quantity: number;
    disposition: ReturnDisposition;
    dispositionReasonItemId: string | null;
    notes: string | null;
  }[];
  witnessUserId: string | null;
  reasonItemId: string | null;
  notes: string | null;
}

export type MedicationAdministrationStatus =
  | 'Scheduled'
  | 'Given'
  | 'NotGiven'
  | 'Held'
  | 'Refused'
  | 'Missed'
  | 'Delayed';

export interface AdministrationSummary {
  id: string;
  scheduledAt: string;
  administeredAt: string | null;
  status: MedicationAdministrationStatus;
  dose: string | null;
  notGivenReason: string | null;
}

/** Dispensed vs administered vs returned, side by side -- three owners, never merged into one total. */
export interface OrderFulfilmentReconciliation {
  pharmacyOrderId: string;
  medicationOrderId: string;
  patientId: string;
  medicationDisplay: string;
  status: PharmacyOrderStatus;
  requestedQuantity: number | null;
  dispensedQuantity: number;
  returnedQuantity: number;
  wastedQuantity: number;
  remainingQuantity: number | null;
  scheduledAdministrations: number;
  givenAdministrations: number;
  missedOrHeldAdministrations: number;
  nextScheduledAt: string | null;
  hasUndeliveredDispense: boolean;
  administrations: AdministrationSummary[];
}

/** A user who can witness a controlled-drug movement or a destruction (spec §22, §28). */
export interface PharmacyStaffMember {
  id: string;
  name: string;
  username: string;
}

// ---- Dispense labels (spec §26, HIS-053) -------------------------------------------------------

export type LabelSymbology = 'Ean13' | 'Code128' | 'Gs1DataMatrix' | 'QrCode';

export interface DispenseLabelTemplate {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  widthMm: number;
  heightMm: number;
  symbology: LabelSymbology;
  isDefault: boolean;
}

/** One render-ready label: the fields, plus the GS1 element string the DataMatrix encodes. */
export interface DispenseLabel {
  dispenseId: string;
  dispenseNumber: string;
  dispenseLineId: string;
  lineOrdinal: number;
  labelSerial: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  medicationGenericName: string;
  medicationGenericNameAr: string | null;
  strengthDisplay: string | null;
  doseFormName: string | null;
  doseFormNameAr: string | null;
  brandName: string;
  brandNameAr: string | null;
  doseInstruction: string | null;
  frequencyInstruction: string | null;
  routeDisplay: string | null;
  instructions: string | null;
  quantity: number;
  lotNumber: string | null;
  expiryDate: string | null;
  beyondUseDate: string | null;
  isHighAlert: boolean;
  isLookAlikeSoundAlike: boolean;
  isControlled: boolean;
  requiresRefrigeration: boolean;
  isSubstitution: boolean;
  pharmacyLocationName: string;
  dispensedAt: string | null;
  gtin: string | null;
  gs1ElementString: string;
  gs1Payload: string;
  /** Derived from the medicine and where it is going, never chosen by whoever prints (spec §26; HIS-103). */
  labelClass: PharmacyLabelClass;
  /** The pharmacy template this rendered through; null when none is configured for the class. */
  pharmacyTemplateId: string | null;
  pharmacyTemplateCode: string | null;
  languageOrder: LabelLanguageOrder;
  /** True when no pharmacy template exists for the class and every block was rendered. */
  usedFallback: boolean;
  /** What will actually print, in order, already in the template’s language order. */
  blocks: RenderedLabelBlock[];
}

export type PharmacyLabelClass =
  | 'InpatientUnitDose'
  | 'OutpatientPrescription'
  | 'Compounded'
  | 'IvAdmixture'
  | 'Hazardous'
  | 'Repackaged'
  | 'Controlled';

export type LabelLanguageOrder = 'EnglishFirst' | 'ArabicFirst';

export type LabelBlock =
  | 'PatientIdentifiers'
  | 'Barcode'
  | 'LotAndExpiry'
  | 'BeyondUseDate'
  | 'StorageLine'
  | 'HazardWarning'
  | 'PharmacyIdentity'
  | 'Directions'
  | 'CounselingLine';

/** One block of a rendered label, already in the template’s language order (HIS-103). */
export interface RenderedLabelBlock {
  block: LabelBlock;
  lines: string[];
}

export interface DispenseLabelSheet {
  template: DispenseLabelTemplate;
  templates: DispenseLabelTemplate[];
  labels: DispenseLabel[];
}

// ---- Unit-dose cycle fill (spec §25, §12; HIS-054) ----------------------------------------------

export interface CycleFillLine {
  pharmacyOrderId: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  bedCode: string | null;
  medicationDisplay: string;
  medicationConceptId: string;
  medicationProductId: string | null;
  productName: string | null;
  stockLotId: string | null;
  lotNumber: string | null;
  availableQuantity: number | null;
  dosesDue: number;
  firstDueAt: string | null;
  onWard: number;
  proposedQuantity: number;
  isExcluded: boolean;
  exclusionReason: string | null;
}

export interface CycleFillProposal {
  wardId: string;
  wardName: string;
  pharmacyLocationId: string;
  windowStart: string;
  windowEnd: string;
  manifestKey: string;
  lines: CycleFillLine[];
}

export interface CycleFillLineInput {
  pharmacyOrderId: string;
  medicationProductId: string;
  quantity: number;
  stockLotId: string | null;
}

export interface ExecuteCycleFillRequest {
  wardId: string;
  pharmacyLocationId: string;
  windowStart: string;
  windowHours: number;
  lines: CycleFillLineInput[];
  receivedByUserId: string | null;
  checkedByUserId: string | null;
}

export interface CycleFillManifestLine {
  dispenseId: string;
  dispenseNumber: string;
  pharmacyOrderId: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  bedCode: string | null;
  medicationDisplay: string;
  productName: string;
  quantity: number;
  lotNumber: string | null;
}

export interface CycleFillManifest {
  manifestKey: string;
  wardId: string;
  wardName: string;
  pharmacyLocationId: string;
  windowStart: string;
  windowEnd: string;
  filledAt: string;
  filledByUserId: string;
  delivered: boolean;
  replayed: boolean;
  lines: CycleFillManifestLine[];
}

export interface WardSummary {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  isActive: boolean;
}

// ---- Queue board (HIS-062) ------------------------------------------------------------------

/**
 * The columns of the board: a reading of the order, not a second state machine. The first five are
 * the pipeline; Modified, Held and Discontinued are the queues spec §12 asks for by name (HIS-082),
 * and each holds orders that are waiting on somebody outside the pharmacy.
 */
export type QueueStage = 'New' | 'Verifying' | 'Preparing' | 'Ready' | 'Delivered' | 'Modified' | 'Held' | 'Discontinued'
  | 'Stat';

export const QUEUE_STAGES: readonly QueueStage[] = [
  'New',
  'Verifying',
  'Preparing',
  'Ready',
  'Delivered',
  'Modified',
  'Held',
  'Discontinued',
];

/**
 * The STAT lane is deliberately NOT in {@link QUEUE_STAGES} (HIS-091): it is a view across the
 * pipeline, not a ninth column. A card in it is also in New or Verifying, and drawing it as another
 * column would say a STAT order is somewhere other than where it is.
 */
export const STAT_LANE: QueueStage = 'Stat';

export interface QueueBoardCard {
  id: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  medicationDisplay: string;
  doseDisplay: string | null;
  frequencyDisplay: string | null;
  priority: OrderPriority;
  status: PharmacyOrderStatus;
  stage: QueueStage;
  orderVersion: number;
  receivedAt: string;
  statusChangedAt: string;
  ageMinutes: number;
  stageMinutes: number;
  slaMinutes: number | null;
  isSlaBreached: boolean;
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  medicationConceptId: string | null;
  isControlled: boolean;
  isHighAlert: boolean;
  isVerifiedForCurrentVersion: boolean;
  openClarificationCount: number;
  remainingQuantity: number | null;
  /** The Inventory hold placed at verification (HIS-074), while it lives. */
  stockReservationId: string | null;
  /** A dispense of this order that Inventory refused and that awaits "Retry issue" (HIS-075). */
  stockIssuePendingDispenseId: string | null;
  /** What the prescriber changed, for the Modified lane's card (HIS-082). */
  amendment: PharmacyOrderAmendment | null;
  /** Why the order was stopped, for the Discontinued lane's card (HIS-082). */
  amendmentReason: string | null;
}

export type DispenseIssueDiscrepancyKind = 'MissingIssue' | 'QuantityMismatch' | 'IssueNotFound';

/** One dispense line whose Inventory issue is missing, absent from the ledger, or of a different quantity (spec §8.1; HIS-075). */
export interface DispenseIssueDiscrepancy {
  dispenseId: string;
  dispenseNumber: string;
  dispenseStatus: DispenseStatus;
  dispenseCreatedAt: string;
  pharmacyOrderId: string | null;
  patientId: string;
  patientName: string;
  pharmacyLocationId: string;
  locationName: string;
  dispenseLineId: string;
  medicationProductId: string;
  productCode: string;
  brandNameEn: string;
  medicationGenericName: string;
  dispensedQuantity: number;
  dispensedStockQuantity: number | null;
  inventoryTransactionId: string | null;
  issuedQuantity: number | null;
  kind: DispenseIssueDiscrepancyKind;
  stockCommitError: string | null;
  stockIssueAttemptCount: number;
  lastStockIssueAttemptAt: string | null;
}

export interface QueueBoardStage {
  stage: QueueStage;
  count: number;
  breachedCount: number;
  cards: QueueBoardCard[];
}

export interface QueueBoardSla {
  priority: OrderPriority;
  stage: QueueStage;
  minutes: number | null;
}

export interface QueueBoard {
  stages: QueueBoardStage[];
  sla: QueueBoardSla[];
  generatedAt: string;
}

export interface QueueBoardActionOutcome {
  pharmacyOrderId: string;
  succeeded: boolean;
  code: string | null;
  message: string | null;
}

export interface QueueBoardActionResult {
  outcomes: QueueBoardActionOutcome[];
  succeededCount: number;
  refusedCount: number;
}

/**
 * The return-eligibility policy in force (spec §28; HIS-093, surfaced by HIS-107): how long a dose
 * may be out of storage and still go back on the shelf, how long after a dispense a return is
 * accepted at all, and whether intact packaging is required.
 */
/**
 * What the hold did, reported back to the pharmacist who signed (spec §8.1; HIS-109).
 *
 * Absent when the outcome was not a verification that claims stock — a rejection gives any earlier
 * hold back and has nothing to report about placing one.
 *
 * There is no partial hold: the reservation is all-or-nothing, so either `held` is true and
 * `heldStockQuantity` says how much, or `reason` says which specific thing stopped it.
 */
export interface VerificationReservation {
  held: boolean;
  reservationId: string | null;
  /** Stock units, not dispensing units: what Inventory moved off the shelf. */
  heldStockQuantity: number | null;
  reason: string;
}

export interface VerificationResult {
  id: string;
  reservation: VerificationReservation | null;
}

export interface ReturnEligibilityPolicy {
  id: string | null;
  facilityId: string | null;
  maxMinutesOutOfStorage: number;
  returnWindowHours: number;
  requirePackagingIntact: boolean;
  /** 'Facility', 'Enterprise' or 'BuiltIn' — where the values in force came from. */
  scopeSource: string;
}
