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
