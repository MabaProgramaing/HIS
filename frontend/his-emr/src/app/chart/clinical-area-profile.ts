/**
 * Which clinical areas of the chart a department actually works in.
 *
 * The chart carries thirty-nine tabs because the hospital as a whole needs thirty-nine. No single
 * clinician does: a physiotherapist opening a knee rehabilitation case has no use for the MAR, the
 * surgical record or the immunisation history, and having to look past them on every patient is
 * how the tab that does matter gets missed. So the chart reads the department of the encounter the
 * patient is currently in and leads with that department's areas.
 *
 * Two rules keep this safe, and they are the reason this is a filter over a fixed list rather than
 * a per-department chart:
 *
 *   1. Nothing is ever removed. The full chart is one click away and the header says so whenever
 *      anything is folded away -- a clinician must always be able to see the whole record, and a
 *      record that quietly hides half of itself is worse than one that shows too much.
 *   2. {@link ALWAYS_RELEVANT_TABS} is not negotiable. Allergies and alerts kill people; they are
 *      shown on an orthopaedic chart, a dental chart and a physiotherapy chart alike.
 *
 * An unmapped or unknown department falls back to the whole chart. Guessing wrong in the direction
 * of showing less is the only failure here that has a clinical cost.
 */
import { ChartTab } from './chart-navigation';

/**
 * Shown on every chart no matter the department. Anything on this list is either a safety signal
 * (allergies, alerts) or the thing a clinician orients by before doing anything else.
 */
export const ALWAYS_RELEVANT_TABS: readonly ChartTab[] = [
  'overview',
  'allergies',
  'alerts',
  'problems',
  'medications',
];

/**
 * The areas nearly every department touches for nearly every patient. Kept separate from the
 * per-department lists so those stay short enough to read as a clinical statement.
 */
const SHARED_TABS: readonly ChartTab[] = [
  'timeline',
  'encounters',
  'diagnoses',
  'clinicalNotes',
  'vitals',
  'orders',
  'labResults',
  'documents',
  'appointments',
  'billing',
  'nursingTasks',
  // A rehabilitation hospital: functional outcome (FIM, Berg, Barthel, TUG) is followed on every chart.
  'outcomeMeasures',
];

/** The department-specific areas, on top of {@link ALWAYS_RELEVANT_TABS} and {@link SHARED_TABS}. */
const AREA_TABS: Readonly<Record<string, readonly ChartTab[]>> = {
  // Bones and the things done to them: imaging leads, and the body map is how the injury is found.
  ORTHO: [
    'anatomicalMap', 'imaging', 'procedures', 'surgery', 'devices', 'woundAssessments',
    'carePlans', 'admissions', 'discharge', 'followUps', 'assessments', 'history',
  ],

  // Rehabilitation is a course of treatment, not an episode: the plan, the repeated assessment and
  // the next appointment are the record. No MAR, no surgical log, no pathology.
  PHYSIO: [
    'anatomicalMap', 'assessments', 'carePlans', 'followUps', 'referrals', 'procedures', 'history',
  ],

  CARDIO: [
    'imaging', 'procedures', 'surgery', 'devices', 'mar', 'carePlans', 'intakeOutput',
    'admissions', 'discharge', 'followUps', 'assessments', 'history',
  ],

  // The only department where growth and immunisations are daily work rather than background.
  PEDS: [
    'growth', 'immunizations', 'imaging', 'assessments', 'followUps', 'admissions',
    'discharge', 'history', 'carePlans',
  ],

  OBGYN: [
    'pregnancy', 'imaging', 'procedures', 'surgery', 'admissions', 'discharge',
    'followUps', 'history', 'carePlans',
  ],

  // Triage is the front door and nothing else uses it; disposition matters more than history.
  EM: [
    'triage', 'imaging', 'procedures', 'mar', 'discharge', 'referrals',
    'anatomicalMap', 'woundAssessments', 'admissions',
  ],

  ICU: [
    'intakeOutput', 'mar', 'imaging', 'devices', 'carePlans', 'procedures',
    'woundAssessments', 'admissions', 'assessments', 'consents',
  ],

  NEURO: [
    'assessments', 'imaging', 'procedures', 'carePlans', 'anatomicalMap',
    'admissions', 'followUps', 'history',
  ],

  DERMA: ['anatomicalMap', 'woundAssessments', 'procedures', 'pathology', 'followUps', 'history'],

  // A psychiatric chart is notes, plan and consent. Imaging and the body map are noise on it.
  PSYCH: [
    'assessments', 'carePlans', 'consents', 'followUps', 'referrals', 'admissions', 'history',
  ],

  OPHTHA: ['procedures', 'surgery', 'imaging', 'assessments', 'anatomicalMap', 'followUps'],

  ENT: ['procedures', 'surgery', 'imaging', 'anatomicalMap', 'pathology', 'followUps'],

  URO: ['procedures', 'surgery', 'imaging', 'devices', 'intakeOutput', 'followUps', 'history'],

  NEPHRO: [
    'intakeOutput', 'devices', 'procedures', 'carePlans', 'mar', 'admissions',
    'imaging', 'followUps', 'history',
  ],

  ONCO: [
    'pathology', 'imaging', 'mar', 'medicationReconciliation', 'procedures', 'carePlans',
    'consents', 'followUps', 'referrals', 'admissions', 'history',
  ],

  // Radiology reads and reports; it does not admit, medicate or follow up.
  RADIO: ['imaging', 'procedures', 'consents'],

  ENDO: ['growth', 'assessments', 'carePlans', 'followUps', 'history', 'medicationReconciliation'],

  DENTAL: ['anatomicalMap', 'procedures', 'imaging', 'consents', 'followUps'],

  // The general clinic sees anything, so it keeps a wide chart deliberately.
  OUTPATIENT: [
    'imaging', 'procedures', 'followUps', 'referrals', 'consultations', 'assessments',
    'history', 'immunizations', 'medicationReconciliation',
  ],
};

export interface ClinicalAreaProfile {
  /** Department catalog code this profile belongs to. */
  code: string;
  /** Every tab the department leads with, safety floor included. */
  tabs: ReadonlySet<ChartTab>;
}

/**
 * The profile for a department code, or null when there is no encounter, no department on it, or
 * no profile for that department -- all of which mean "show the whole chart".
 */
export function clinicalAreaProfileFor(departmentCode: string | null | undefined): ClinicalAreaProfile | null {
  if (!departmentCode) {
    return null;
  }

  const code = departmentCode.trim().toUpperCase();
  const areaTabs = AREA_TABS[code];

  if (areaTabs === undefined) {
    return null;
  }

  return { code, tabs: new Set([...ALWAYS_RELEVANT_TABS, ...SHARED_TABS, ...areaTabs]) };
}
