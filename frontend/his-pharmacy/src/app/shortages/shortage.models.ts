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

export interface ShortageBoardRow {
  shortage: MedicationShortage;
  onHandQuantity: number;
  openOrderCount: number;
  affectedPatientCount: number;
  hasUsableAlternative: boolean;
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
