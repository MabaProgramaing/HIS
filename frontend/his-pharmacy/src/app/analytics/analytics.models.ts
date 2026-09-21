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
