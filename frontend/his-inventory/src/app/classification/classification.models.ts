/** Consumption-value class. Computed from what was used, never set by hand. */
export type AbcClass = 'A' | 'B' | 'C';

/** Clinical criticality. A judgement someone makes, never inferred from spend. */
export type VedClass = 'Vital' | 'Essential' | 'Desirable';

export interface ItemClassification {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  abc: AbcClass | null;
  ved: VedClass | null;
  combinedClass: string | null;
  annualConsumptionValue: number | null;
  cumulativeValuePercent: number | null;
  abcCalculatedAt: string | null;
  abcPeriodStart: string | null;
  abcPeriodEnd: string | null;
  vedSetByUserId: string | null;
  vedSetAt: string | null;
  vedRationale: string | null;
  suggestedCountIntervalDays: number | null;
}

export interface AbcAnalysisResult {
  periodStart: string;
  periodEnd: string;
  itemsAnalysed: number;
  classA: number;
  classB: number;
  classC: number;
  totalConsumptionValue: number;
  classAValueShare: number;
}

export interface RunAbcAnalysisRequest {
  periodStart: string;
  periodEnd: string;
  classAThresholdPercent: number;
  classBThresholdPercent: number;
}

export interface SetVedRequest {
  ved: VedClass;
  rationale: string | null;
}

export const ABC_CLASSES: readonly AbcClass[] = ['A', 'B', 'C'];

export const VED_CLASSES: readonly VedClass[] = ['Vital', 'Essential', 'Desirable'];
