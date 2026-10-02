import { ClinicalLookupItem } from '../../clinical-reference/clinical-reference.service';
import { FindingSeverity, Laterality } from '../../anatomical-findings/anatomical-finding.models';

/**
 * A region on the intake body map. `structureCode` is the anatomical-structure master's code, so a
 * region resolves to a real structure id before anything is saved -- the map is a picker over
 * reference data, never a source of free-text sites.
 *
 * `x`/`y` are the marker's position as a percentage of the anterior silhouette; `lateral` regions
 * have a mirror twin, and `hidden` ones (the back) have no point on a front view at all and are
 * picked from the list only.
 */
export interface BodyRegion {
  key: string;
  structureCode: string;
  labelKey: string;
  x: number;
  y: number;
  lateral: boolean;
  hidden?: boolean;
}

export const BODY_REGIONS: readonly BodyRegion[] = [
  { key: 'head', structureCode: 'head', labelKey: 'emr.s.regionHead', x: 50, y: 6, lateral: false },
  { key: 'neck', structureCode: 'neck', labelKey: 'emr.s.regionNeck', x: 50, y: 14.5, lateral: false },
  { key: 'shoulder', structureCode: 'shoulder', labelKey: 'emr.s.regionShoulder', x: 31, y: 19, lateral: true },
  { key: 'arm', structureCode: 'arm', labelKey: 'emr.s.regionArm', x: 21, y: 33, lateral: true },
  { key: 'chest', structureCode: 'chest', labelKey: 'emr.s.regionChest', x: 50, y: 23, lateral: false },
  { key: 'abdomen', structureCode: 'abdomen', labelKey: 'emr.s.regionAbdomen', x: 50, y: 36, lateral: false },
  { key: 'back', structureCode: 'spine', labelKey: 'emr.s.regionBack', x: 50, y: 30, lateral: false, hidden: true },
  { key: 'hip', structureCode: 'hip', labelKey: 'emr.s.regionHip', x: 38, y: 47, lateral: true },
  { key: 'leg', structureCode: 'leg', labelKey: 'emr.s.regionLeg', x: 40, y: 72, lateral: true },
];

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
  laterality: Laterality;
  injuryType: ClinicalLookupItem;
  painScore: number;
  swelling: boolean;
  rangeOfMotion: ClinicalLookupItem;
  description: string;
}
