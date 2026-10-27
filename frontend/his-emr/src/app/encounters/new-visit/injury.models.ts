import { ClinicalLookupItem } from '../../clinical-reference/clinical-reference.service';
import { FindingSeverity, Laterality } from '../../anatomical-findings/anatomical-finding.models';
import { BodyChartMark, ChartPoint, mirrorPoint, regionAt } from '../../body-chart/body-chart.models';

/**
 * A region on the intake body map. `structureCode` is the anatomical-structure master's code, so a
 * region resolves to a real structure id before anything is saved -- the map is a picker over
 * reference data, never a source of free-text sites.
 *
 * `point` is where the region's circle goes when it is picked from the list rather than on the body chart: on
 * the patient's right for a lateral region, and on the back view for the back.
 */
export interface BodyRegion {
  key: string;
  structureCode: string;
  labelKey: string;
  point: ChartPoint;
  lateral: boolean;
}

export const BODY_REGIONS: readonly BodyRegion[] = [
  { key: 'head', structureCode: 'head', labelKey: 'emr.s.regionHead', point: { view: 'Anterior', x: 0.5, y: 0.08 }, lateral: false },
  { key: 'neck', structureCode: 'neck', labelKey: 'emr.s.regionNeck', point: { view: 'Anterior', x: 0.5, y: 0.18 }, lateral: false },
  { key: 'shoulder', structureCode: 'shoulder', labelKey: 'emr.s.regionShoulder', point: { view: 'Anterior', x: 0.31, y: 0.235 }, lateral: true },
  { key: 'arm', structureCode: 'arm', labelKey: 'emr.s.regionArm', point: { view: 'Anterior', x: 0.19, y: 0.34 }, lateral: true },
  { key: 'chest', structureCode: 'chest', labelKey: 'emr.s.regionChest', point: { view: 'Anterior', x: 0.5, y: 0.3 }, lateral: false },
  { key: 'abdomen', structureCode: 'abdomen', labelKey: 'emr.s.regionAbdomen', point: { view: 'Anterior', x: 0.5, y: 0.42 }, lateral: false },
  { key: 'back', structureCode: 'spine', labelKey: 'emr.s.regionBack', point: { view: 'Posterior', x: 0.5, y: 0.38 }, lateral: false },
  { key: 'hip', structureCode: 'hip', labelKey: 'emr.s.regionHip', point: { view: 'Anterior', x: 0.4, y: 0.51 }, lateral: true },
  { key: 'leg', structureCode: 'leg', labelKey: 'emr.s.regionLeg', point: { view: 'Anterior', x: 0.4, y: 0.73 }, lateral: true },
];

/** The circle every injury gets on the chart, as a fraction of the view's height. */
export const INJURY_MARK_SIZE = 0.035;

/** The intake region each body-chart region belongs to: the chart is finer than the structures a visit records. */
const CHART_REGION_KEYS: Readonly<Record<string, string>> = {
  HEAD: 'head', OCCIPUT: 'head', NECK: 'neck', SHOULDER: 'shoulder', 'UPPER-ARM': 'arm', FOREARM: 'arm', HAND: 'arm',
  CHEST: 'chest', ABDOMEN: 'abdomen', FLANK: 'abdomen', 'UPPER-BACK': 'back', 'LOWER-BACK': 'back',
  HIP: 'hip', BUTTOCK: 'hip', THIGH: 'leg', KNEE: 'leg', POPLITEAL: 'leg', LEG: 'leg', CALF: 'leg', FOOT: 'leg', HEEL: 'leg',
};

/** The region and side a point on the body chart stands for. */
export function injuryRegionAt(point: ChartPoint): { region: BodyRegion; laterality: Laterality } | null {
  const code = regionAt(point.view, point.x, point.y);
  const side = code.match(/-(R|L)$/)?.[1];
  const region = BODY_REGIONS.find((r) => r.key === CHART_REGION_KEYS[code.replace(/-(R|L)$/, '')]);
  if (!region) {
    return null;
  }
  return { region, laterality: region.lateral && side ? (side === 'L' ? 'Left' : 'Right') : 'NotApplicable' };
}

/** Where a region picked from the list is drawn: its default point, moved to the patient's left when that is the side. */
export function defaultInjuryPoint(region: BodyRegion, laterality: Laterality): ChartPoint {
  return region.lateral && laterality === 'Left' ? mirrorPoint(region.point) : region.point;
}

/** The chart's circles: one per injury already added, then the one being written. */
export function injuryMarks(points: readonly (ChartPoint | null)[]): BodyChartMark[] {
  return points.filter((p): p is ChartPoint => p !== null).map((p) => ({ ...p, size: INJURY_MARK_SIZE }));
}

/** The sides a lateral region can be recorded on; a midline region is always NotApplicable. */
export const INJURY_LATERALITIES: readonly Laterality[] = ['Left', 'Right', 'Bilateral'];

/** 0-10 numeric rating scale. */
export const PAIN_SCORES: readonly number[] = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

export const INJURY_DESCRIPTION_MAX = 500;

/**
 * The finding's severity follows the pain score's conventional NRS bands rather than being asked
 * for twice: 0-3 mild, 4-6 moderate, 7-10 severe.
 */
export function severityForPain(painScore: number): FindingSeverity {
  if (painScore >= 7) {
    return 'Severe';
  }

  return painScore >= 4 ? 'Moderate' : 'Mild';
}

/** The translation key for a pain score's band, for the select's option labels. */
export function painBandKey(painScore: number): string {
  if (painScore === 0) {
    return 'emr.s.painNone';
  }

  return `emr.s.pain${severityForPain(painScore)}`;
}

/** The translation key naming a side. */
export function lateralityKey(side: Laterality): string {
  switch (side) {
    case 'Left': return 'emr.s.sideLeft';
    case 'Right': return 'emr.s.sideRight';
    case 'Bilateral': return 'emr.s.sideBoth';
    default: return 'emr.s.sideNotApplicable';
  }
}

/** One injury as the wizard holds it until the visit is opened. */
export interface InjuryDraft {
  region: BodyRegion;
  /** Where it was marked on the body chart. */
  point: ChartPoint;
  laterality: Laterality;
  injuryType: ClinicalLookupItem;
  painScore: number;
  swelling: boolean;
  rangeOfMotion: ClinicalLookupItem;
  description: string;
}
