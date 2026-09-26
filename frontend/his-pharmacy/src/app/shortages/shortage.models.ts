import { MedicationAlternativeType } from '../formulary/formulary.models';

export type ShortageSeverity = 'Limited' | 'Critical' | 'Unavailable';

export const SHORTAGE_SEVERITIES: ShortageSeverity[] = ['Limited', 'Critical', 'Unavailable'];

export interface ShortageAlternative {
  alternativeConceptId: string;
  alternativeName: string;
  alternativeType: MedicationAlternativeType;
  rank: number;
  requiresPrescriberApproval: boolean;
  /** An alternative that is itself short is not an alternative, and the board says so. */
  isAlsoShort: boolean;
}

export interface MedicationShortage {
  id: string;
  medicationConceptId: string;
  medicationName: string;
  medicationCode: string;
  medicationProductId: string | null;
  productBrandName: string | null;
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  severity: ShortageSeverity;
  startDate: string;
  endDate: string | null;
  expectedResolutionDate: string | null;
  reasonItemId: string;
  reasonName: string | null;
  source: string | null;
  guidance: string | null;
  declaredByUserId: string;
  declaredByName: string;
  declaredAt: string;
  isResolved: boolean;
  alternatives: ShortageAlternative[];
}

/** How the days of cover compare with how long a delivery takes (Inventory's judgement, HIS-052). */
export type StockCoverStatus = 'Unknown' | 'Covered' | 'Tight' | 'Short';

export interface ShortageBoardRow {
  shortage: MedicationShortage;
  onHandQuantity: number;
  openOrderCount: number;
  affectedPatientCount: number;
  hasUsableAlternative: boolean;
  /** Alternatives in stock that the hospital's rules do not forbid (spec §40; HIS-097). */
  eligibleAlternativeCount: number;
  /**
   * A shortage with patients waiting and nothing anybody may dispense instead. The row that needs a
   * person rather than a screen — and the one a board that only counts alternatives hides.
   */
  isUnresolved: boolean;
  /** On-hand over the recent daily rate of issue; null when nothing was issued — the shelf is not running out. */
  coverDays: number | null;
  /** The shortest measured order-to-receipt time among the medication's products; null when none was received lately. */
  supplierLeadTimeDays: number | null;
  coverStatus: StockCoverStatus;
}

/**
 * Why a shortage has no answer: nothing is listed, everything listed is short too, or the hospital's
 * own rules forbid what is left. Three different conversations, so the board names which one.
 */
export function unresolvedReason(row: ShortageBoardRow): 'none' | 'allShort' | 'forbidden' | null {
  if (!row.isUnresolved) {
    return null;
  }

  if (row.shortage.alternatives.length === 0) {
    return 'none';
  }

  return row.hasUsableAlternative ? 'forbidden' : 'allShort';
}

export interface DeclareShortageRequest {
  medicationConceptId: string;
  severity: ShortageSeverity;
  startDate: string;
  reasonItemId: string;
  medicationProductId: string | null;
  pharmacyLocationId: string | null;
  expectedResolutionDate: string | null;
  source: string | null;
  guidance: string | null;
}

export interface UpdateShortageRequest {
  severity: ShortageSeverity;
  reasonItemId: string;
  expectedResolutionDate: string | null;
  source: string | null;
  guidance: string | null;
}

// ---- The projection: what will bite and when (spec §9; HIS-125, screen by HIS-170) ----------------

/**
 * How urgent a projected shortage is.
 *
 * <b>`Unknown` is not a mild grade.</b> It means there is no measured rate of consumption to project
 * from, so the item is unranked rather than safe — and it is counted separately for that reason.
 */
export type ShortageProjectionGrade = 'AlreadyShort' | 'Imminent' | 'Soon' | 'Covered' | 'Unknown';

export interface ProjectedShortageRow {
  medicationConceptId: string;
  medicationName: string;
  inventoryItemId: string;
  warehouseId: string;
  availableQuantity: number;
  reservedQuantity: number;
  openDemandQuantity: number;
  unreservedDemandQuantity: number;
  openInboundQuantity: number;
  projectedSupply: number;
  averageDailyConsumption: number;
  /**
   * Days until supply runs out at the measured rate, or null when there is no rate to project from —
   * <b>never a large number standing in for "never"</b>, because a sort by time-to-shortage would then
   * bury a real risk under an item nobody has touched.
   */
  daysUntilShortage: number | null;
  grade: ShortageProjectionGrade;
  /** Whether a shortage has also been DECLARED for this item. A governance fact, not a stock reading. */
  hasDeclaredShortage: boolean;
  /** The server's own words for why the row is graded as it is. Shown, never re-derived. */
  explanation: string;
}

export interface ProjectedShortage {
  pharmacyLocationId: string;
  horizonDays: number;
  alreadyShortCount: number;
  imminentCount: number;
  soonCount: number;
  unknownCount: number;
  rows: ProjectedShortageRow[];
}

export function projectionTone(grade: ShortageProjectionGrade): 'success' | 'danger' | 'warn' | 'secondary' {
  switch (grade) {
    case 'AlreadyShort':
      return 'danger';
    case 'Imminent':
      return 'warn';
    case 'Covered':
      return 'success';
    default:
      // Soon and Unknown are both "not yet, and not safe either".
      return 'secondary';
  }
}
