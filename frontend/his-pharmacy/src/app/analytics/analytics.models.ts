export interface OperationalDashboard {
  awaitingVerification: number;
  urgentAwaitingVerification: number;
  oldestUrgentWaitMinutes: number | null;
  clarificationsPending: number;
  verifiedAwaitingPreparation: number;
  preparationsAwaitingCheck: number;
  readyForDelivery: number;
  partiallyFilled: number;
  activeShortages: number;
  criticalShortages: number;
  openRecallFollowUps: number;
  compoundingQueue: number;
  overdueCompounding: number;
  /** Lots on the pharmacy’s own shelves within the near-expiry window (spec §46.1; HIS-100). */
  nearExpiryLots: number;
  /** Lots under an active recall, swept or not. */
  recalledLots: number;
}

export interface SafetyDashboard {
  highSeverityIssuesRaised: number;
  highSeverityIssuesOverridden: number;
  interventionsRaised: number;
  interventionsPending: number;
  /** Null rather than zero when nothing has been decided yet — an empty denominator is not a rejection. */
  interventionAcceptanceRate: number | null;
  stewardshipInterventions: number;
  openControlledDiscrepancies: number;
  escalatedControlledDiscrepancies: number;
  highAlertDispenses: number;
  criticalClarificationsPending: number;
  degradedDecisionSupportVerifications: number;
  /** Reconciliation completion (spec §46.2; the figure HIS-095 made measurable). */
  reconciliationsCompleted: number;
  reconciliationsOutstanding: number;
  /** Null rather than zero when there is nothing to reconcile. */
  reconciliationCompletionRate: number | null;
  reconciliationDiscrepanciesOpen: number;
}

export interface ConsumptionRow {
  medicationConceptId: string;
  medicationName: string;
  medicationCode: string;
  quantityDispensed: number;
  quantityReturned: number;
  quantityWasted: number;
  netQuantity: number;
  dispenseCount: number;
  patientCount: number;
  isControlled: boolean;
  isHighAlert: boolean;
}

export interface ConsumptionReport {
  fromDate: string;
  toDate: string;
  totalDispensed: number;
  totalReturned: number;
  totalWasted: number;
  rows: ConsumptionRow[];
}

export interface TurnaroundReport {
  fromDate: string;
  toDate: string;
  ordersReceived: number;
  ordersVerified: number;
  ordersDispensed: number;
  averageVerificationMinutes: number | null;
  medianVerificationMinutes: number | null;
  averageDispenseMinutes: number | null;
  medianDispenseMinutes: number | null;
  verifiedWithinTargetCount: number;
  targetMinutes: number;
}

/** Which way consumption is cut (spec §46.3; HIS-121). */
export type ConsumptionDimension = 'Medication' | 'Product' | 'PharmacyLocation' | 'Department';

export interface ConsumptionGroupRow {
  groupId: string | null;
  groupName: string;
  groupCode: string | null;
  quantityDispensed: number;
  quantityReturned: number;
  quantityWasted: number;
  netQuantity: number;
  dispenseCount: number;
  patientCount: number;
}

export interface ConsumptionByDimension {
  dimension: ConsumptionDimension;
  fromDate: string;
  toDate: string;
  totalDispensed: number;
  totalReturned: number;
  totalWasted: number;
  rows: ConsumptionGroupRow[];
}

export interface MoverRow {
  rank: number;
  medicationConceptId: string;
  medicationName: string;
  medicationCode: string;
  netQuantity: number;
  dispenseCount: number;
  shareOfTotal: number;
}

export interface Movers {
  fromDate: string;
  toDate: string;
  totalNetQuantity: number;
  rankedCount: number;
  fastest: MoverRow[];
  slowest: MoverRow[];
}

export interface ConsumptionDrillRow {
  dispenseId: string;
  dispenseNumber: string;
  finalizedAt: string | null;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  medicationConceptId: string;
  medicationName: string;
  medicationProductId: string;
  productName: string;
  pharmacyLocationId: string;
  locationName: string;
  departmentName: string | null;
  lotNumber: string | null;
  quantity: number;
}

export interface ConsumptionDrill {
  dimension: ConsumptionDimension;
  groupId: string | null;
  fromDate: string;
  toDate: string;
  totalQuantity: number;
  lineCount: number;
  rows: ConsumptionDrillRow[];
}

export interface StockOutRow {
  pharmacyLocationId: string;
  locationName: string;
  medicationConceptId: string;
  medicationName: string;
  medicationProductId: string;
  detectedAt: string;
  openDays: number;
  openDemandCount: number;
  openDemandQuantity: number;
}

/**
 * Stock-outs open **now**, not a frequency — the worklist reuses one row per condition and
 * overwrites its detection time when it reopens, so "how many times" is not recorded anywhere.
 */
export interface StockOutExposure {
  openStockOutCount: number;
  longestOpenDays: number;
  unmetDemandQuantity: number;
  rows: StockOutRow[];
}

export type RecallExposureKind = 'Dispense' | 'Preparation' | 'Kit' | 'FloorStock';

export interface RecallExposureRow {
  productRecallId: string;
  exposureKind: RecallExposureKind;
  exposureCount: number;
  quantity: number;
  retrievedQuantity: number;
  outstandingQuantity: number;
  patientCount: number;
  acknowledgedCount: number;
}

export interface RecallExposure {
  fromDate: string;
  toDate: string;
  recallCount: number;
  totalQuantity: number;
  totalRetrievedQuantity: number;
  rows: RecallExposureRow[];
}

export interface WorkloadRow {
  pharmacyLocationId: string | null;
  pharmacyLocationName: string;
  userId: string | null;
  userName: string;
  verificationCount: number;
  dispenseCount: number;
  interventionCount: number;
  preparationCount: number;
}

// ---- Turnaround at the tail, and the outpatient journey (spec §46.4; HIS-122, screens by HIS-169) --

/**
 * One measured step, with the volume behind it.
 *
 * <b>`count` is not decoration.</b> A p99 over four orders is a different claim from a p99 over four
 * thousand, and a manager cannot read the percentile safely without it — so the table shows it in its own
 * column rather than in a tooltip.
 */
export interface TurnaroundStep {
  step: string;
  count: number;
  meanMinutes: number | null;
  p50Minutes: number | null;
  p90Minutes: number | null;
  p99Minutes: number | null;
  withinTargetCount: number;
  targetMinutes: number;
}

export interface TurnaroundPercentileReport {
  fromDate: string;
  toDate: string;
  ordersReceived: number;
  steps: TurnaroundStep[];
}

/**
 * The outpatient prescription's journey: received, filled, collected.
 *
 * <b>A different report from the order turnaround, not an extra column on it.</b> The last step — the wait
 * at the counter — is the part a patient experiences and the part no order-level figure sees at all.
 */
export interface OutpatientTurnaroundReport {
  fromDate: string;
  toDate: string;
  prescriptionsReceived: number;
  prescriptionsFilled: number;
  prescriptionsCollected: number;
  steps: TurnaroundStep[];
}

/**
 * The step names the backend emits, in one place so a label cannot drift from the figure it names.
 *
 * <b>Every one carries its anchor, and one of them carries a limitation.</b> `ReceivedToFill` and
 * `ReceivedToCollection` start when the <em>pharmacy received</em> the prescription, <b>not when it was
 * written</b>: `OutpatientPrescription` records `ValidFrom` as a <em>date</em> and keeps no prescribed-at
 * instant, so a minutes-level "written → filled" is not measurable from what exists. The order's
 * `ReceivedAt` is a real business instant and the earliest honest anchor. <b>A chart that silently means
 * something narrower than its title is the same defect class as a comment nothing enforces</b> — so the
 * label says "from receipt" and the page states the reason underneath.
 */
export const TURNAROUND_STEP_KEYS: Record<string, string> = {
  Verification: 'analytics.steps.verification',
  Dispense: 'analytics.steps.dispense',
  ReceivedToFill: 'analytics.steps.receivedToFill',
  FillToCollection: 'analytics.steps.fillToCollection',
  ReceivedToCollection: 'analytics.steps.receivedToCollection',
};

export function turnaroundStepKey(step: string): string {
  return TURNAROUND_STEP_KEYS[step] ?? step;
}
