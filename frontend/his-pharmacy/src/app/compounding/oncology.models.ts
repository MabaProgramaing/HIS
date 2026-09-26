import { FormulaVersionStatus } from './compounding.models';

/** What a protocol's dose number is expressed per (spec §35; HIS-113). */
export type OncologyDoseBasis = 'FlatDose' | 'PerSquareMetre' | 'PerKilogram' | 'AreaUnderCurve';

export const ONCOLOGY_DOSE_BASES: readonly OncologyDoseBasis[] = [
  'FlatDose',
  'PerSquareMetre',
  'PerKilogram',
  'AreaUnderCurve',
];

/** How an ordered dose compared to the regimen's band for that cycle and day. */
export type OncologyDoseVerdict = 'WithinBand' | 'BelowBand' | 'AboveBand' | 'NoBandForThisDay' | 'CannotEvaluate';

export interface OncologyDoseBand {
  id: string;
  medicationConceptId: string;
  medicationName: string;
  basis: OncologyDoseBasis;
  plannedDose: number;
  minimumDose: number | null;
  maximumDose: number | null;
  doseUnitOfMeasureId: string | null;
  doseUnitCode: string | null;
  routeItemId: string | null;
}

export interface OncologyProtocolDay {
  id: string;
  dayNumber: number;
  description: string | null;
  bands: OncologyDoseBand[];
}

export interface OncologyProtocolVersion {
  id: string;
  oncologyProtocolId: string;
  version: number;
  status: FormulaVersionStatus;
  cycleLengthDays: number;
  numberOfCycles: number | null;
  reference: string | null;
  notes: string | null;
  publishedByUserId: string | null;
  publishedByName: string | null;
  publishedAt: string | null;
  retiredAt: string | null;
  days: OncologyProtocolDay[];
}

export interface OncologyProtocol {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  tumourGroupItemId: string | null;
  tumourGroupName: string | null;
  treatmentIntentItemId: string | null;
  treatmentIntentName: string | null;
  isActive: boolean;
  versions: OncologyProtocolVersion[];
}

/** One drug's dose on an order, and how the regimen judged it. */
export interface OncologyDoseBandCheck {
  id: string;
  compoundingOrderId: string;
  medicationConceptId: string;
  medicationName: string;
  orderedDose: number;
  doseUnitOfMeasureId: string | null;
  doseUnitCode: string | null;
  allowedMinimum: number | null;
  allowedMaximum: number | null;
  verdict: OncologyDoseVerdict;
  explanation: string | null;
  isOffProtocol: boolean;
  isResolved: boolean;
  overrideReasonItemId: string | null;
  overrideReasonName: string | null;
  overriddenByUserId: string | null;
  overriddenByName: string | null;
  overriddenAt: string | null;
  overrideNotes: string | null;
  secondCheckByUserId: string | null;
  secondCheckByName: string | null;
  secondCheckAt: string | null;
}

export interface OncologyDoseBandInput {
  medicationConceptId: string;
  basis: OncologyDoseBasis;
  plannedDose: number;
  minimumDose: number | null;
  maximumDose: number | null;
  doseUnitOfMeasureId: string | null;
  routeItemId: string | null;
}

export interface OncologyProtocolDayInput {
  dayNumber: number;
  description: string | null;
  bands: OncologyDoseBandInput[];
}

export interface SaveOncologyProtocolRequest {
  id: string | null;
  code: string;
  nameEn: string;
  nameAr: string | null;
  tumourGroupItemId: string | null;
  treatmentIntentItemId: string | null;
}

export interface SaveOncologyProtocolVersionRequest {
  versionId: string | null;
  cycleLengthDays: number;
  numberOfCycles: number | null;
  reference: string | null;
  notes: string | null;
  days: OncologyProtocolDayInput[];
}

export interface PlacementRequest {
  oncologyProtocolVersionId: string;
  cycleNumber: number;
  dayNumber: number;
}

export interface DeviationRequest {
  reasonItemId: string;
  notes: string | null;
}
