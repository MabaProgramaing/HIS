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
  /** How the score is written when it is not the number itself (Ashworth 1+ is stored as 1.5). */
  display?: string | null;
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
  /** Profile: each item graded on its own (Modified Ashworth), only the items examined, and no total. */
  kind: 'Scored' | 'Timed' | 'Profile';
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
  /** Null for a profile instrument, which has no total. */
  total: number | null;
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

/** A score as the instrument writes it: "1+" for Ashworth's 1.5, otherwise the number. */
export function gradeText(instrument: OutcomeInstrument, itemCode: string, value: number): string {
  const option = itemsOf(instrument)
    .find((item) => item.code === itemCode)
    ?.options.find((o) => o.value === value);
  return option?.display ?? String(value);
}

export interface OutcomeGrade {
  code: string;
  name: string;
  grade: string;
  value: number;
}

/** The items a profile measure graded, in the instrument's order (Ashworth: each muscle group and side examined). */
export function gradesOf(instrument: OutcomeInstrument, measure: OutcomeMeasure, arabic: boolean): OutcomeGrade[] {
  return itemsOf(instrument).flatMap((item) => {
    const response = measure.responses.find((r) => r.itemCode === item.code);
    return response
      ? [{ code: item.code, name: bilingual(arabic, item.nameEn, item.nameAr), grade: gradeText(instrument, item.code, response.value), value: response.value }]
      : [];
  });
}

export interface OutcomePreview {
  /** Every item (a timed test: at least one trial and the aid; a profile: at least one item) is answered. */
  complete: boolean;
  answered: number;
  required: number;
  total: number | null;
  subscores: Record<string, number>;
  band: OutcomeBand | null;
}

/**
 * The live score while the form is filled in, with the server's rules: a scored instrument sums every item
 * (and needs each item's mode where it has one); a timed test is the mean of its trials, to 0.1 s; a profile
 * grades only the items examined and has no total.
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

  if (instrument.kind === 'Profile') {
    const graded = items.filter((item) => values[item.code] !== undefined).length;
    return { complete: graded > 0, answered: graded, required: items.length, total: null, subscores: {}, band: null };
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
  /** Null for a profile instrument, which is compared item by item. */
  change: number | null;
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

  const change = latest.total !== null && baseline.total !== null ? Math.round((latest.total - baseline.total) * 10) / 10 : null;
  return {
    baseline,
    latest,
    change,
    improved: change === null || change === 0 ? null : instrument.higherIsBetter ? change > 0 : change < 0,
  };
}
