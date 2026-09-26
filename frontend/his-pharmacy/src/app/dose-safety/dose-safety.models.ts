/** Which equation produced a renal number (spec §20; HIS-088). */
export type RenalFunctionMethod = 'CockcroftGault' | 'CkdEpi2021' | 'ReportedByLaboratory';

/**
 * How risky an order is, which is what decides how old its parameters may be. Ordered: an order is
 * often several of these at once and the strictest governs.
 */
export type ParameterRiskClass = 'Standard' | 'HepaticAdjusted' | 'RenalAdjusted' | 'Paediatric' | 'HighAlert';

export type DoseCheckOutcome = 'NotApplicable' | 'Within' | 'Exceeded' | 'CannotEvaluate';

export interface ParameterMaxAge {
  weightAdultDays: number;
  weightPaediatricDays: number;
  creatinineDays: number;
  hepaticDays: number;
  paediatricUnderYears: number;
}

export interface ParameterPolicy {
  id: string | null;
  facilityId: string | null;
  riskClass: ParameterRiskClass;
  maxAge: ParameterMaxAge;
  /** False means refuse: a stale parameter cannot be signed past, whatever permission the pharmacist holds. */
  allowStaleOverride: boolean;
  renalMethod: RenalFunctionMethod;
  /** Where the rule in force came from: the facility's row, the enterprise's, or the built-in. */
  scopeSource: string;
}

export interface SaveParameterPolicyRequest {
  riskClass: ParameterRiskClass;
  weightMaxAgeDays: number;
  creatinineMaxAgeDays: number;
  hepaticMaxAgeDays: number;
  allowStaleOverride: boolean;
  renalMethod: RenalFunctionMethod;
  facilityId?: string | null;
}

/** One kept calculation, with the inputs it stands on (spec §20). */
export interface DoseCalculation {
  id: string;
  pharmacyOrderId: string;
  pharmacyVerificationId: string | null;
  calculatedAt: string;
  calculatedByUserId: string;
  calculatedByName: string;
  ageYears: number | null;
  biologicalSex: string | null;
  weightKg: number | null;
  heightCm: number | null;
  serumCreatinineMgDl: number | null;
  bodySurfaceAreaM2: number | null;
  inputsFresh: boolean;
  renalMethod: RenalFunctionMethod | null;
  renalMethodVersion: string | null;
  renalFunctionMlMin: number | null;
  dosePerKg: number | null;
  maxDosePerKg: number | null;
  dosePerKgPerDay: number | null;
  maxDosePerKgPerDay: number | null;
  dosePerBsa: number | null;
  maxDosePerBsa: number | null;
  maxSingleDose: number | null;
  paediatricOutcome: DoseCheckOutcome;
  concentrationMgPerMl: number | null;
  totalVolumeMl: number | null;
  durationMinutes: number | null;
  rateMlPerHour: number | null;
  notes: string | null;
}

export interface RecordDoseCalculationRequest {
  pharmacyOrderId: string;
  dosesPerDay?: number | null;
  totalVolumeMl?: number | null;
  durationMinutes?: number | null;
}

/** Green when inside every limit, red when over one, amber when a limit could not be checked. */
export function outcomeTone(outcome: DoseCheckOutcome): 'success' | 'danger' | 'warn' | 'secondary' {
  switch (outcome) {
    case 'Within':
      return 'success';
    case 'Exceeded':
      return 'danger';
    case 'CannotEvaluate':
      return 'warn';
    default:
      return 'secondary';
  }
}
