/**
 * Standardized rehabilitation outcome measures. The instrument definitions (items, scores, subtotals, bands)
 * come from the server, fixed and versioned; the server scores every administration. The scoring here is a
 * live preview while the form is filled in, and the comparison helpers read the stored results.
 */

export type OutcomeTimepoint = 'Admission' | 'Interim' | 'Discharge' | 'FollowUp';
export const OUTCOME_TIMEPOINTS: OutcomeTimepoint[] = ['Admission', 'Interim', 'Discharge', 'FollowUp'];

export type OutcomeBandTone = 'Good' | 'Caution' | 'Danger';

export interface OutcomeOption {
  value: number;
  labelEn: string;
  labelAr: string;
}

export interface OutcomeMode {
  code: string;
  labelEn: string;
  labelAr: string;
}

export interface OutcomeItem {
  code: string;
  nameEn: string;
  nameAr: string;
  options: OutcomeOption[];
  modes: OutcomeMode[] | null;
  hintEn: string | null;
  hintAr: string | null;
}

export interface OutcomeSection {
  code: string;
  nameEn: string;
  nameAr: string;
  items: OutcomeItem[];
}

export interface OutcomeSubscore {
  code: string;
  nameEn: string;
  nameAr: string;
  itemCodes: string[];
}

export interface OutcomeBand {
  code: string;
  from: number;
  below: number | null;
  rangeLabel: string;
  labelEn: string;
  labelAr: string;
  tone: OutcomeBandTone;
}

export interface OutcomeInstrument {
  code: string;
  version: number;
  nameEn: string;
  nameAr: string;
  shortName: string;
  kind: 'Scored' | 'Timed';
  min: number;
  max: number;
  higherIsBetter: boolean;
  requiresLicence: boolean;
  instructionsEn: string;
  instructionsAr: string;
  sections: OutcomeSection[];
  subscores: OutcomeSubscore[];
  bands: OutcomeBand[];
  timed: { trials: number; maxSeconds: number } | null;
  context: { labelEn: string; labelAr: string; options: OutcomeMode[] } | null;
  notice: string | null;
}

export interface OutcomeInstrumentEntry {
  definition: OutcomeInstrument;
  isActive: boolean;
}

export interface OutcomeResponse {
  itemCode: string;
  value: number;
  mode: string | null;
}

export interface OutcomeMeasure {
  id: string;
  patientId: string;
  encounterId: string | null;
  admissionId: string | null;
  instrumentCode: string;
  instrumentVersion: number;
  timepoint: OutcomeTimepoint;
  total: number;
  subscores: Record<string, number>;
  bandCode: string | null;
  contextCode: string | null;
  notes: string | null;
  assessedAt: string;
  assessedBy: string;
  assessedByName: string | null;
  responses: OutcomeResponse[];
  enteredInErrorAt: string | null;
  enteredInErrorReason: string | null;
  followUpId: string | null;
}

export interface RecordOutcomeMeasureRequest {
  patientId: string;
  instrumentCode: string;
  timepoint: OutcomeTimepoint;
  responses: OutcomeResponse[];
  contextCode: string | null;
  notes: string | null;
  encounterId: string | null;
  followUpId: string | null;
}

/** Arabic text when the reader is in Arabic and there is one; otherwise English. */
export function bilingual(arabic: boolean, en: string, ar: string | null | undefined): string {
  return (arabic && ar) || en;
}

export function itemsOf(instrument: OutcomeInstrument): OutcomeItem[] {
  return instrument.sections.flatMap((section) => section.items);
}

export function bandFor(instrument: OutcomeInstrument, result: number): OutcomeBand | null {
  return instrument.bands.find((band) => result >= band.from && (band.below === null || result < band.below)) ?? null;
}

export function bandByCode(instrument: OutcomeInstrument, code: string | null): OutcomeBand | null {
  return code ? (instrument.bands.find((band) => band.code === code) ?? null) : null;
}

export interface OutcomePreview {
  /** Every item (or, for a timed test, at least one trial and the aid) is answered. */
  complete: boolean;
  answered: number;
  required: number;
  total: number | null;
  subscores: Record<string, number>;
  band: OutcomeBand | null;
}

/**
 * The live score while the form is filled in, with the server's rules: a scored instrument sums every item
 * (and needs each item's mode where it has one); a timed test is the mean of its trials, to 0.1 s.
 */
export function previewScore(
  instrument: OutcomeInstrument,
  values: Partial<Record<string, number>>,
  modes: Partial<Record<string, string>>,
  context: string | null,
): OutcomePreview {
  const items = itemsOf(instrument);

  if (instrument.kind === 'Timed') {
    const trials = items.map((item) => values[item.code]).filter((value): value is number => value !== undefined && value > 0);
    const total = trials.length > 0 ? Math.round((trials.reduce((sum, value) => sum + value, 0) / trials.length) * 10) / 10 : null;
    return {
      complete: trials.length > 0 && (!instrument.context || !!context),
      answered: trials.length,
      required: items.length,
      total,
      subscores: {},
      band: total === null ? null : bandFor(instrument, total),
    };
  }

  const answered = items.filter((item) => values[item.code] !== undefined && (!item.modes?.length || !!modes[item.code]));
  const complete = answered.length === items.length;
  const sum = (codes: string[]) => codes.reduce((total, code) => total + (values[code] ?? 0), 0);
  const total = complete ? sum(items.map((item) => item.code)) : null;

  return {
    complete,
    answered: answered.length,
    required: items.length,
    total,
    subscores: complete ? Object.fromEntries(instrument.subscores.map((s) => [s.code, sum(s.itemCodes)])) : {},
    band: total === null ? null : bandFor(instrument, total),
  };
}

export interface OutcomeComparison {
  baseline: OutcomeMeasure;
  latest: OutcomeMeasure;
  change: number;
  /** True when the change is clinically in the right direction (up for most scales, down for timed tests). */
  improved: boolean | null;
}

/**
 * Admission against discharge for the most recent episode that has both; otherwise the first score of the
 * latest episode against its latest. Entered-in-error scores never count.
 */
export function compare(instrument: OutcomeInstrument, measures: OutcomeMeasure[]): OutcomeComparison | null {
  const valid = measures
    .filter((m) => m.instrumentCode === instrument.code && !m.enteredInErrorAt)
    .sort((a, b) => a.assessedAt.localeCompare(b.assessedAt));

  if (valid.length < 2) {
    return null;
  }

  const latestEpisode = valid[valid.length - 1].admissionId;
  const episode = valid.filter((m) => m.admissionId === latestEpisode);
  const pool = episode.length >= 2 ? episode : valid;

  const baseline = pool.find((m) => m.timepoint === 'Admission') ?? pool[0];
  const latest = [...pool].reverse().find((m) => m.timepoint === 'Discharge') ?? pool[pool.length - 1];

  if (baseline.id === latest.id) {
    return null;
  }

  const change = Math.round((latest.total - baseline.total) * 10) / 10;
  return {
    baseline,
    latest,
    change,
    improved: change === 0 ? null : instrument.higherIsBetter ? change > 0 : change < 0,
  };
}
