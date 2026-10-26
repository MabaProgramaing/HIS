/**
 * The physiotherapy assessment as the server stores it (schema version 1). Every coded value is an enum, a code
 * from the fixed reference lists (ranges of motion, muscle groups, reflexes, body regions) or the id of a
 * reference-catalog item; free text is kept for narrative only.
 */

export type DurationUnit = 'Days' | 'Weeks' | 'Months' | 'Years';
export type OnsetMode = 'Sudden' | 'Gradual' | 'Traumatic';
export type ConditionCourse = 'Improving' | 'Stationary' | 'Deteriorating';
export type BodyChartView = 'Anterior' | 'LateralRight' | 'LateralLeft' | 'Posterior';
export type BloodPressureStatus = 'High' | 'Low' | 'Normal';
export type DiabetesStatus = 'Type1' | 'Type2' | 'None';
export type AlcoholUse = 'None' | 'Regular' | 'Occasional';
export type MaritalStatus = 'Single' | 'Married' | 'Divorced' | 'Widowed';
export type SocioeconomicStatus = 'Poor' | 'Fair' | 'Good' | 'Excellent';
export type SkinTemperature = 'Normal' | 'Warm' | 'Cold';
export type SwellingKind = 'None' | 'Pitting' | 'NonPitting';
export type ScarKind = 'None' | 'Adherent' | 'NonAdherent';
export type EndFeel = 'Normal' | 'Empty' | 'Hard' | 'Firm' | 'Soft' | 'Springy' | 'Spasm';
export type BodySide = 'Right' | 'Left';
export type SensationResult = 'Intact' | 'Impaired' | 'Absent';
export type SpecialTestResult = 'Positive' | 'Negative';
export type GaitPattern = 'Normal' | 'Antalgic' | 'Trendelenburg' | 'Hemiplegic' | 'Ataxic' | 'Steppage' | 'Scissoring' | 'Parkinsonian';
export type IcfCategory = 'BodyFunction' | 'Activity' | 'Participation' | 'Environmental' | 'Personal';
export type GoalTerm = 'Short' | 'Long';
export type TimeOfDay = 'morningNprs' | 'activityNprs' | 'nightNprs';

export interface PhysioDuration {
  value: number;
  unit: DurationUnit;
}

export interface YesNoNote {
  answer: boolean | null;
  note?: string | null;
}

export interface PhysioSubjective {
  chiefComplaint?: string | null;
  onset?: PhysioDuration | null;
  mode?: OnsetMode | null;
  mechanism?: string | null;
  condition?: ConditionCourse | null;
}

export interface PainSite {
  view: BodyChartView;
  /** Centre and size as fractions of the view, so the circle scales with the drawing. */
  x: number;
  y: number;
  size: number;
  regionCode: string;
  onset?: PhysioDuration | null;
  characterIds?: string[];
  morningNprs?: number | null;
  activityNprs?: number | null;
  nightNprs?: number | null;
  aggravatingIds?: string[];
  easingIds?: string[];
}

export interface PhysioPain {
  notApplicable?: boolean;
  sites?: PainSite[];
  radiation?: boolean | null;
  associatedSymptomIds?: string[];
}

export interface PhysioHistory {
  tuberculosis?: boolean | null;
  asthma?: boolean | null;
  bloodPressure?: BloodPressureStatus | null;
  diabetes?: DiabetesStatus | null;
  cardiac?: YesNoNote | null;
  previousInjuries?: YesNoNote | null;
  surgeries?: YesNoNote | null;
  hereditary?: YesNoNote | null;
  consanguinity?: boolean | null;
  cigarettesPerDay?: number | null;
  smokingSince?: string | null;
  alcohol?: AlcoholUse | null;
  alcoholSince?: string | null;
  occupationId?: string | null;
  hobbies?: string | null;
  homeFloor?: number | null;
  homeStairs?: number | null;
  maritalStatus?: MaritalStatus | null;
  sons?: number | null;
  daughters?: number | null;
  familySupport?: boolean | null;
  socioeconomic?: SocioeconomicStatus | null;
  functionalHistory?: string | null;
}

export interface RomEntry {
  movementCode: string;
  side: BodySide | null;
  active: number | null;
  passive: number | null;
  endFeel: EndFeel | null;
}

export interface MmtEntry {
  muscleCode: string;
  side: BodySide | null;
  grade: number;
}

export interface ReflexEntry {
  reflexCode: string;
  side: BodySide;
  grade: number;
}

export interface SpecialTestEntry {
  testId: string;
  side: BodySide | null;
  result: SpecialTestResult;
}

export interface PhysioObjective {
  postureFindingIds?: string[];
  skinFindingIds?: string[];
  temperature?: SkinTemperature | null;
  tenderness?: boolean | null;
  spasm?: boolean | null;
  swelling?: SwellingKind | null;
  crepitus?: boolean | null;
  scar?: ScarKind | null;
  adhesion?: boolean | null;
  rom?: RomEntry[];
  mmt?: MmtEntry[];
  reflexes?: ReflexEntry[];
  superficialSensation?: SensationResult | null;
  deepSensation?: SensationResult | null;
  combinedSensation?: SensationResult | null;
  specialTests?: SpecialTestEntry[];
  gait?: GaitPattern | null;
  stepLengthCm?: number | null;
  strideLengthCm?: number | null;
  trueLengthRightCm?: number | null;
  trueLengthLeftCm?: number | null;
  apparentLengthRightCm?: number | null;
  apparentLengthLeftCm?: number | null;
  notes?: string | null;
}

export interface IcfEntry {
  category: IcfCategory;
  text: string;
}

export interface PhysioGoal {
  text: string;
  term: GoalTerm;
  targetDate?: string | null;
  carePlanId?: string | null;
}

export interface HomeExercise {
  exerciseId: string;
  sets?: number | null;
  reps?: number | null;
  timesPerDay?: number | null;
}

export interface PhysioPlan {
  summary?: string | null;
  icf?: IcfEntry[];
  goals?: PhysioGoal[];
  interventionIds?: string[];
  sessionsPerWeek?: number | null;
  weeks?: number | null;
  homeProgramme?: HomeExercise[];
}

export interface PhysioContent {
  subjective?: PhysioSubjective | null;
  pain?: PhysioPain | null;
  history?: PhysioHistory | null;
  objective?: PhysioObjective | null;
  plan?: PhysioPlan | null;
}

export interface PhysioAssessment {
  id: string;
  patientId: string;
  encounterId: string | null;
  kind: 'Initial' | 'Reassessment';
  status: 'Draft' | 'Final';
  previousAssessmentId: string | null;
  content: PhysioContent;
  assessedAt: string;
  assessedBy: string;
  assessedByName: string | null;
  finalizedAt: string | null;
  enteredInErrorAt: string | null;
  enteredInErrorReason: string | null;
}

export interface RomMovement {
  code: string;
  nameEn: string;
  nameAr: string;
  normalDegrees: number;
  bilateral: boolean;
}

export interface MmtMuscle {
  code: string;
  nameEn: string;
  nameAr: string;
  bilateral: boolean;
}

export interface PhysioReflex {
  code: string;
  nameEn: string;
  nameAr: string;
  kind: 'DeepTendon' | 'Superficial' | 'Pathological';
}

export interface BodyRegion {
  code: string;
  nameEn: string;
  nameAr: string;
}

export interface PhysioReference {
  romMovements: RomMovement[];
  mmtMuscles: MmtMuscle[];
  reflexes: PhysioReflex[];
  bodyRegions: BodyRegion[];
}

/** The reference catalogs the form's coded lists come from (Reference Data). */
export const PHYSIO_CATALOGS = {
  painCharacter: 'pain-character',
  aggravating: 'pain-aggravating-factor',
  easing: 'pain-easing-factor',
  associated: 'pain-associated-symptom',
  posture: 'posture-finding',
  skin: 'skin-finding',
  specialTest: 'special-test',
  intervention: 'physio-intervention',
  homeExercise: 'home-exercise',
  occupation: 'occupation',
} as const;

export type PhysioCatalog = (typeof PHYSIO_CATALOGS)[keyof typeof PHYSIO_CATALOGS];

export interface CatalogOption {
  id: string;
  code: string;
  label: string;
}

/** The body chart's four views with their drawing size; circle sizes are fractions of the view's height. */
export const BODY_VIEWS: { view: BodyChartView; asset: string; width: number; height: number }[] = [
  { view: 'Anterior', asset: 'physio/body-anterior.svg', width: 180, height: 399 },
  { view: 'LateralRight', asset: 'physio/body-lateral-right.svg', width: 60, height: 198 },
  { view: 'LateralLeft', asset: 'physio/body-lateral-left.svg', width: 60, height: 196 },
  { view: 'Posterior', asset: 'physio/body-posterior.svg', width: 180, height: 401 },
];

/**
 * The region a point on a view falls in, from its position as fractions of the drawing (calibrated on the
 * drawing's landmarks: chin, shoulders, elbows, wrists, groin, knees, ankles). The patient's right is the
 * viewer's left on the front view and the viewer's right on the back view.
 */
export function regionAt(view: BodyChartView, fx: number, fy: number): string {
  if (view === 'LateralRight' || view === 'LateralLeft') {
    const s = view === 'LateralRight' ? 'R' : 'L';
    if (fy < 0.18) return 'HEAD';
    if (fy < 0.22) return 'NECK';
    if (fy < 0.36) return `SHOULDER-${s}`;
    if (fy < 0.47) return `FLANK-${s}`;
    if (fy < 0.55) return `HIP-${s}`;
    if (fy < 0.7) return `THIGH-${s}`;
    if (fy < 0.78) return `KNEE-${s}`;
    if (fy < 0.92) return `LEG-${s}`;
    return `FOOT-${s}`;
  }

  const front = view === 'Anterior';
  const s = (front ? fx < 0.5 : fx > 0.5) ? 'R' : 'L';
  if (fy < 0.16) return front ? 'HEAD' : 'OCCIPUT';
  if (fy < 0.2) return 'NECK';
  if ((fx < 0.26 || fx > 0.74) && fy > 0.22 && fy < 0.64) {
    if (fy < 0.37) return `UPPER-ARM-${s}`;
    if (fy < 0.5) return `FOREARM-${s}`;
    return `HAND-${s}`;
  }
  if (fy < 0.27 && (fx < 0.36 || fx > 0.64)) return `SHOULDER-${s}`;
  if (fy < 0.36) return front ? 'CHEST' : 'UPPER-BACK';
  if (fy < 0.47) return front ? 'ABDOMEN' : 'LOWER-BACK';
  if (fy < 0.56) return front ? `HIP-${s}` : `BUTTOCK-${s}`;
  if (fy < 0.69) return `THIGH-${s}`;
  if (fy < 0.77) return front ? `KNEE-${s}` : `POPLITEAL-${s}`;
  if (fy < 0.91) return front ? `LEG-${s}` : `CALF-${s}`;
  return front ? `FOOT-${s}` : `HEEL-${s}`;
}

/** The special-test group (the test code's prefix) that examines a region. */
export function testGroupFor(regionCode: string): string | null {
  const region = regionCode.replace(/-(R|L)$/, '');
  const groups: Record<string, string> = {
    KNEE: 'KNEE', POPLITEAL: 'KNEE', THIGH: 'HIP', HIP: 'HIP', BUTTOCK: 'SPINE', 'LOWER-BACK': 'SPINE', 'UPPER-BACK': 'SPINE',
    NECK: 'SPINE', OCCIPUT: 'SPINE', SHOULDER: 'SHOULDER', 'UPPER-ARM': 'SHOULDER', FOREARM: 'ELBOW', HAND: 'WRIST',
    LEG: 'ANKLE', CALF: 'ANKLE', FOOT: 'ANKLE', HEEL: 'ANKLE', FLANK: 'SPINE',
  };
  return groups[region] ?? null;
}

export interface PainLevel {
  key: string;
  tone: 'good' | 'caution' | 'warning' | 'danger';
}

/**
 * The VAS level an NPRS number reads as. The form's VAS line puts NIL, very mild, mild, moderate, severe, very
 * severe and intolerable on seven evenly spaced marks from 0 to 10; a number takes the nearest mark.
 */
export function painLevel(nprs: number): PainLevel {
  if (nprs <= 0) return { key: 'nil', tone: 'good' };
  if (nprs <= 2) return { key: 'veryMild', tone: 'good' };
  if (nprs <= 4) return { key: 'mild', tone: 'caution' };
  if (nprs === 5) return { key: 'moderate', tone: 'warning' };
  if (nprs <= 7) return { key: 'severe', tone: 'warning' };
  if (nprs <= 9) return { key: 'verySevere', tone: 'danger' };
  return { key: 'intolerable', tone: 'danger' };
}

/** The highest pain recorded at any time of day, at any site; null when none is scored. */
export function worstPain(pain: PhysioPain | null | undefined): number | null {
  const scores = (pain?.sites ?? []).flatMap((site) => [site.morningNprs, site.activityNprs, site.nightNprs]).filter((v): v is number => typeof v === 'number');
  return scores.length > 0 ? Math.max(...scores) : null;
}
