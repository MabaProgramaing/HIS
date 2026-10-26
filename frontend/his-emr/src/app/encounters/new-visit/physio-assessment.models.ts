/**
 * The physiotherapy assessment New Visit records with the visit (the API's PhysiotherapyAssessmentContent).
 * Every option list below is the form's own, in its order; nothing here is a clinical scale of our making.
 */

export type DurationUnit = 'Days' | 'Months' | 'Years';
export type ModeOfOnset = 'Sudden' | 'Gradual' | 'Traumatic';
export type ConditionCourse = 'Improved' | 'Stationary' | 'Deteriorate';
export type BodyView = 'Anterior' | 'Posterior' | 'Lateral';
export type PainCharacter =
  | 'Sharp'
  | 'Dull'
  | 'Throbbing'
  | 'Burning'
  | 'Cramping'
  | 'Electric'
  | 'Numbness'
  | 'Tingling'
  | 'PinsAndNeedles'
  | 'Stabbing'
  | 'Aching';
export type BloodPressureStatus = 'Hyper' | 'Hypotension' | 'Normal';
export type DiabetesStatus = 'Type1' | 'Type2' | 'NotDiabetic';
export type AlcoholPattern = 'Continuous' | 'Intermittent';
export type AllergyAnswer = 'Yes' | 'Unknown';
export type MaritalStatus = 'Married' | 'Single';
export type FamilySupport = 'Supported' | 'NotSupported';
export type SocioeconomicStatus = 'Poor' | 'Fair' | 'Good' | 'Excellent';
export type PostureFinding = 'Scoliosis' | 'Kyphosis' | 'Lordosis';
export type SymmetryFinding = 'ScapularWinging' | 'ShoulderSymmetry' | 'HipSymmetry';
export type SkinFinding = 'Redness' | 'Bruises' | 'Swelling' | 'Scar' | 'Edema';
export type ScarAdherence = 'Adherent' | 'NonAdherent';
export type SwellingType = 'Pitting' | 'NonPitting';
export type EndFeel = 'Normal' | 'Abnormal';

export interface DurationValue {
  value: number | null;
  unit: DurationUnit | null;
}

export interface YesNoExplained {
  answer: boolean | null;
  explanation: string | null;
}

export interface MonthYear {
  month: number | null;
  year: number | null;
}

/** One SOCRATE pain: its circle on the body diagram (fractions of the view) and the per-pain properties. */
export interface PainSite {
  view: BodyView;
  x: number;
  y: number;
  radius: number;
  onset: DurationValue;
  character: PainCharacter[];
  morningNprs: number | null;
  dayActivityNprs: number | null;
  nightNprs: number | null;
  exacerbatingRelievingFactor: string | null;
  severityNprs: number | null;
}

export interface PhysioAssessment {
  subjective: {
    presentHistory: {
      dateOfOnset: DurationValue;
      mechanismOfInjury: string | null;
      modeOfOnset: ModeOfOnset | null;
      condition: ConditionCourse | null;
    };
    pain: {
      notApplicable: boolean;
      sites: PainSite[];
      radiation: boolean | null;
      associatedSymptoms: string | null;
    };
  };
  pastHistory: {
    tuberculosis: boolean | null;
    bronchialAsthma: boolean | null;
    bloodPressure: BloodPressureStatus | null;
    diabetes: DiabetesStatus | null;
    cardiacProblems: YesNoExplained;
    previousInjuriesFractures: YesNoExplained;
    surgeries: YesNoExplained;
  };
  familyHistory: {
    hereditary: YesNoExplained;
    consanguinity: boolean | null;
  };
  personalHistory: {
    cigarettesPerDay: number | null;
    cigarettesSince: MonthYear;
    alcoholAmount: string | null;
    alcoholPattern: AlcoholPattern | null;
    alcoholSince: MonthYear;
  };
  medicalHistory: {
    currentMedication: string | null;
    longTermMedicationUse: string | null;
    allergies: AllergyAnswer | null;
    allergyCause: string | null;
  };
  socialHistory: {
    occupation: string | null;
    hobbiesSportsRecreation: string | null;
    homeFloorNumber: number | null;
    homeStairs: number | null;
    maritalStatus: MaritalStatus | null;
    sons: number | null;
    daughters: number | null;
    family: FamilySupport | null;
    socioeconomicStatus: SocioeconomicStatus | null;
  };
  functionalHistory: string | null;
  objective: {
    observation: {
      general: {
        anteriorView: string | null;
        lateralView: string | null;
        posteriorView: string | null;
        posture: PostureFinding[];
        symmetry: SymmetryFinding[];
        abnormalGait: boolean | null;
      };
      local: {
        skinSoftTissue: SkinFinding[];
        attitudeSupine: string | null;
        attitudeSitting: string | null;
        attitudeStanding: string | null;
        deformities: string | null;
      };
    };
    palpation: {
      temperature: string | null;
      tenderness: string | null;
      temperatureVariationOfSkin: string | null;
      spasm: string | null;
      scar: ScarAdherence | null;
      swelling: SwellingType | null;
      crepitusAbnormalSounds: string | null;
      adhesion: string | null;
    };
    vitalSigns: {
      systolicBp: number | null;
      diastolicBp: number | null;
      heartRate: number | null;
      respiratoryRate: number | null;
      temperature: number | null;
      spO2: number | null;
    };
    rangeOfMotion: { active: string | null; passive: string | null };
    endFeel: EndFeel | null;
    manualMuscleTesting: string | null;
    sensory: {
      pain: string | null;
      temperature: string | null;
      lightTouch: string | null;
      pressure: string | null;
      movementSense: string | null;
      positionSense: string | null;
      stereognosis: string | null;
      tactileLocalization: string | null;
      twoPointDiscrimination: string | null;
    };
    reflexes: {
      biceps: string | null;
      triceps: string | null;
      patellar: string | null;
      achilles: string | null;
      abdominal: string | null;
      plantar: string | null;
      cremasteric: string | null;
      babinski: string | null;
      hoffman: string | null;
      clonus: string | null;
    };
    dermatomesMyotomes: string | null;
    limbLength: { apparent: string | null; true: string | null };
    gait: { typeOfGait: string | null; strideLength: string | null; stepLength: string | null };
    adl: string | null;
    specialTests: string | null;
    xrayMriEmg: string | null;
    balance: string | null;
    musclesTone: string | null;
    coordination: string | null;
  };
  summaryMainProblem: string | null;
  icf: {
    bodyStructureFunction: string | null;
    activityLimitations: string | null;
    participationRestrictions: string | null;
    environmentalFactors: string | null;
    personalFactors: string | null;
  };
  goals: { shortTerm: string | null; longTerm: string | null };
  treatmentPlan: string | null;
  homeProgramme: string | null;
}

export interface Option<T> {
  value: T;
  labelKey: string;
}

const options = <T extends string>(prefix: string, values: readonly T[]): Option<T>[] =>
  values.map((value) => ({ value, labelKey: `emr.pa.${prefix}.${value}` }));

export const DURATION_UNITS = options<DurationUnit>('unit', ['Days', 'Months', 'Years']);
export const MODES_OF_ONSET = options<ModeOfOnset>('modeOfOnset', ['Sudden', 'Gradual', 'Traumatic']);
export const CONDITIONS = options<ConditionCourse>('condition', ['Improved', 'Stationary', 'Deteriorate']);
export const BODY_VIEWS: readonly BodyView[] = ['Anterior', 'Posterior', 'Lateral'];
export const PAIN_CHARACTERS = options<PainCharacter>('character', [
  'Sharp',
  'Dull',
  'Throbbing',
  'Burning',
  'Cramping',
  'Electric',
  'Numbness',
  'Tingling',
  'PinsAndNeedles',
  'Stabbing',
  'Aching',
]);
export const BLOOD_PRESSURE = options<BloodPressureStatus>('bloodPressure', ['Hyper', 'Hypotension', 'Normal']);
export const DIABETES = options<DiabetesStatus>('diabetes', ['Type1', 'Type2', 'NotDiabetic']);
export const ALCOHOL_PATTERNS = options<AlcoholPattern>('alcoholPattern', ['Continuous', 'Intermittent']);
export const ALLERGY_ANSWERS = options<AllergyAnswer>('allergy', ['Yes', 'Unknown']);
export const MARITAL_STATUSES = options<MaritalStatus>('marital', ['Married', 'Single']);
export const FAMILY_SUPPORT = options<FamilySupport>('family', ['Supported', 'NotSupported']);
export const SOCIOECONOMIC = options<SocioeconomicStatus>('socioeconomic', ['Poor', 'Fair', 'Good', 'Excellent']);
export const POSTURE = options<PostureFinding>('posture', ['Scoliosis', 'Kyphosis', 'Lordosis']);
export const SYMMETRY = options<SymmetryFinding>('symmetry', ['ScapularWinging', 'ShoulderSymmetry', 'HipSymmetry']);
export const SKIN = options<SkinFinding>('skin', ['Redness', 'Bruises', 'Swelling', 'Scar', 'Edema']);
export const SCAR = options<ScarAdherence>('scar', ['Adherent', 'NonAdherent']);
export const SWELLING = options<SwellingType>('swelling', ['Pitting', 'NonPitting']);
export const END_FEEL = options<EndFeel>('endFeel', ['Normal', 'Abnormal']);
export const YES_NO: Option<boolean>[] = [
  { value: true, labelKey: 'emr.s.yes' },
  { value: false, labelKey: 'emr.s.no' },
];

/** Time of day is scored 1 to 10 on the NPRS, as the form writes it. */
export const TIME_NPRS: readonly number[] = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

/** Severity spans the 0-10 VAS / NPRS scale. */
export const SEVERITY_NPRS: readonly number[] = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10];

/** The three times of day a pain is scored at. */
export const PAIN_TIMES = [
  { key: 'morningNprs', labelKey: 'emr.pa.time.morning' },
  { key: 'dayActivityNprs', labelKey: 'emr.pa.time.dayActivity' },
  { key: 'nightNprs', labelKey: 'emr.pa.time.night' },
] as const;

/** The VAS descriptive scale, as the form lists it from 0 to 10. */
export type VasLevel = 'Nil' | 'VeryMild' | 'Mild' | 'Moderate' | 'Severe' | 'VerySevere' | 'Intolerable';

/**
 * The source document's VAS line: NIL, VERY MILD, MILD, MODERATE, SEVERE, VERY SEVERE and INTOLERABLE stand on its
 * seven evenly spaced marks from 0 to 10 (0, 1.67, 3.33, 5, 6.67, 8.33, 10). A whole NPRS number takes the label of
 * the mark it is nearest to.
 */
export const VAS_BANDS: readonly { level: VasLevel; from: number; to: number }[] = [
  { level: 'Nil', from: 0, to: 0 },
  { level: 'VeryMild', from: 1, to: 2 },
  { level: 'Mild', from: 3, to: 4 },
  { level: 'Moderate', from: 5, to: 5 },
  { level: 'Severe', from: 6, to: 7 },
  { level: 'VerySevere', from: 8, to: 9 },
  { level: 'Intolerable', from: 10, to: 10 },
];

export function vasLevel(nprs: number | null): VasLevel | null {
  if (nprs === null) {
    return null;
  }

  return VAS_BANDS.find((band) => nprs >= band.from && nprs <= band.to)?.level ?? null;
}

/** The body diagram and the VAS scale, from the source document. */
export const PHYSIO_IMAGES = {
  views: {
    Anterior: 'physio/body-anterior.png',
    Posterior: 'physio/body-posterior.png',
    Lateral: 'physio/body-lateral.png',
  } satisfies Record<BodyView, string>,
  vasScale: 'physio/vas-scale.jpg',
};

const duration = (): DurationValue => ({ value: null, unit: null });
const explained = (): YesNoExplained => ({ answer: null, explanation: null });
const monthYear = (): MonthYear => ({ month: null, year: null });

export function newPainSite(view: BodyView, x: number, y: number): PainSite {
  return {
    view,
    x,
    y,
    radius: 0.06,
    onset: duration(),
    character: [],
    morningNprs: null,
    dayActivityNprs: null,
    nightNprs: null,
    exacerbatingRelievingFactor: null,
    severityNprs: null,
  };
}

export function emptyPhysioAssessment(): PhysioAssessment {
  return {
    subjective: {
      presentHistory: { dateOfOnset: duration(), mechanismOfInjury: null, modeOfOnset: null, condition: null },
      pain: { notApplicable: false, sites: [], radiation: null, associatedSymptoms: null },
    },
    pastHistory: {
      tuberculosis: null,
      bronchialAsthma: null,
      bloodPressure: null,
      diabetes: null,
      cardiacProblems: explained(),
      previousInjuriesFractures: explained(),
      surgeries: explained(),
    },
    familyHistory: { hereditary: explained(), consanguinity: null },
    personalHistory: { cigarettesPerDay: null, cigarettesSince: monthYear(), alcoholAmount: null, alcoholPattern: null, alcoholSince: monthYear() },
    medicalHistory: { currentMedication: null, longTermMedicationUse: null, allergies: null, allergyCause: null },
    socialHistory: {
      occupation: null,
      hobbiesSportsRecreation: null,
      homeFloorNumber: null,
      homeStairs: null,
      maritalStatus: null,
      sons: null,
      daughters: null,
      family: null,
      socioeconomicStatus: null,
    },
    functionalHistory: null,
    objective: {
      observation: {
        general: { anteriorView: null, lateralView: null, posteriorView: null, posture: [], symmetry: [], abnormalGait: null },
        local: { skinSoftTissue: [], attitudeSupine: null, attitudeSitting: null, attitudeStanding: null, deformities: null },
      },
      palpation: {
        temperature: null,
        tenderness: null,
        temperatureVariationOfSkin: null,
        spasm: null,
        scar: null,
        swelling: null,
        crepitusAbnormalSounds: null,
        adhesion: null,
      },
      vitalSigns: { systolicBp: null, diastolicBp: null, heartRate: null, respiratoryRate: null, temperature: null, spO2: null },
      rangeOfMotion: { active: null, passive: null },
      endFeel: null,
      manualMuscleTesting: null,
      sensory: {
        pain: null,
        temperature: null,
        lightTouch: null,
        pressure: null,
        movementSense: null,
        positionSense: null,
        stereognosis: null,
        tactileLocalization: null,
        twoPointDiscrimination: null,
      },
      reflexes: {
        biceps: null,
        triceps: null,
        patellar: null,
        achilles: null,
        abdominal: null,
        plantar: null,
        cremasteric: null,
        babinski: null,
        hoffman: null,
        clonus: null,
      },
      dermatomesMyotomes: null,
      limbLength: { apparent: null, true: null },
      gait: { typeOfGait: null, strideLength: null, stepLength: null },
      adl: null,
      specialTests: null,
      xrayMriEmg: null,
      balance: null,
      musclesTone: null,
      coordination: null,
    },
    summaryMainProblem: null,
    icf: {
      bodyStructureFunction: null,
      activityLimitations: null,
      participationRestrictions: null,
      environmentalFactors: null,
      personalFactors: null,
    },
    goals: { shortTerm: null, longTerm: null },
    treatmentPlan: null,
    homeProgramme: null,
  };
}

/**
 * The assessment as the API takes it: text trimmed, blanks dropped, and the form's own rules applied ("Not
 * applicable" pain carries no SOCRATE answers; an explanation only behind a Yes). Null when nothing was entered,
 * so a visit opened without an assessment records none.
 */
export function toAssessmentRequest(assessment: PhysioAssessment): unknown | null {
  const draft: PhysioAssessment = JSON.parse(JSON.stringify(assessment)) as PhysioAssessment;
  const pain = draft.subjective.pain;

  if (pain.notApplicable) {
    pain.sites = [];
    pain.radiation = null;
    pain.associatedSymptoms = null;
  }

  for (const answer of [
    draft.pastHistory.cardiacProblems,
    draft.pastHistory.previousInjuriesFractures,
    draft.pastHistory.surgeries,
    draft.familyHistory.hereditary,
  ]) {
    if (answer.answer !== true) {
      answer.explanation = null;
    }
  }

  if (draft.medicalHistory.allergies !== 'Yes') {
    draft.medicalHistory.allergyCause = null;
  }

  const pruned = prune(draft);
  return pruned === undefined ? null : pruned;
}

/** Drops empty text, nulls, empty lists and objects left with nothing in them; undefined when nothing remains. */
function prune(node: unknown): unknown {
  if (node === null || node === undefined) {
    return undefined;
  }

  if (typeof node === 'string') {
    const text = node.trim();
    return text.length ? text : undefined;
  }

  if (Array.isArray(node)) {
    // A pain site is kept for its circle even when no property is filled in yet.
    const items = node.map((item) => (isPainSite(item) ? prunePainSite(item) : prune(item))).filter((item) => item !== undefined);
    return items.length ? items : undefined;
  }

  if (typeof node === 'object') {
    const entries = Object.entries(node as Record<string, unknown>)
      .map(([key, value]) => [key, prune(value)] as const)
      .filter(([, value]) => value !== undefined);

    // A lone `false` for "pain not applicable" is not an answer on its own.
    const meaningful = entries.filter(([key, value]) => !(key === 'notApplicable' && value === false));
    return meaningful.length ? Object.fromEntries(entries) : undefined;
  }

  return node;
}

function isPainSite(item: unknown): item is PainSite {
  return typeof item === 'object' && item !== null && 'view' in item && 'radius' in item;
}

function prunePainSite(site: PainSite): unknown {
  const { view, x, y, radius, ...properties } = site;
  const rest = prune(properties) as Record<string, unknown> | undefined;
  return { view, x: round(x), y: round(y), radius: round(radius), ...(rest ?? {}) };
}

const round = (value: number): number => Math.round(value * 10000) / 10000;
