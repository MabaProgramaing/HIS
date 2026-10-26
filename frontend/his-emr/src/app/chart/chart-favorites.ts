/**
 * The chart areas a department reaches for first, pinned above the chart's section menu.
 *
 * The chart used to fold away the areas a department did not list, which made the record look
 * smaller than it is: a clinician who could not see a tab assumed it was empty. Nothing is hidden
 * any more. A department instead gets a short list of favourites on top of the full menu, and each
 * clinician can star or unstar areas to make the list their own (kept per user and per department
 * in this browser).
 *
 * An unmapped department, or no open encounter, falls back to {@link GENERAL_FAVORITES}.
 */
import { ChartTab } from './chart-navigation';

export const GENERAL_FAVORITES: readonly ChartTab[] = ['problems', 'medications', 'vitals', 'orders', 'labResults'];

const DEPARTMENT_FAVORITES: Readonly<Record<string, readonly ChartTab[]>> = {
  // Rehabilitation is a course of treatment: the plan, the repeated measure and the next session.
  PHYSIO: ['physioAssessment', 'outcomeMeasures', 'carePlans', 'followUps', 'anatomicalMap', 'appointments'],
  ORTHO: ['imaging', 'anatomicalMap', 'procedures', 'surgery', 'carePlans', 'followUps'],
  NEURO: ['physioAssessment', 'assessments', 'outcomeMeasures', 'imaging', 'carePlans', 'followUps'],
  CARDIO: ['vitals', 'orders', 'labResults', 'imaging', 'medications', 'procedures'],
  PEDS: ['growth', 'immunizations', 'vitals', 'medications', 'followUps'],
  OBGYN: ['pregnancy', 'imaging', 'labResults', 'procedures', 'followUps'],
  EM: ['triage', 'vitals', 'orders', 'labResults', 'imaging', 'mar'],
  ICU: ['vitals', 'intakeOutput', 'mar', 'labResults', 'devices', 'nursingTasks'],
  DERMA: ['anatomicalMap', 'woundAssessments', 'procedures', 'pathology', 'followUps'],
  PSYCH: ['clinicalNotes', 'assessments', 'carePlans', 'consents', 'followUps'],
  OPHTHA: ['procedures', 'surgery', 'imaging', 'assessments', 'followUps'],
  ENT: ['procedures', 'surgery', 'imaging', 'pathology', 'followUps'],
  URO: ['procedures', 'imaging', 'labResults', 'intakeOutput', 'followUps'],
  NEPHRO: ['intakeOutput', 'labResults', 'mar', 'devices', 'vitals'],
  ONCO: ['pathology', 'labResults', 'mar', 'imaging', 'carePlans', 'consents'],
  RADIO: ['imaging', 'orders', 'consents'],
  ENDO: ['labResults', 'growth', 'medications', 'carePlans', 'followUps'],
  DENTAL: ['anatomicalMap', 'procedures', 'imaging', 'consents'],
  OUTPATIENT: ['problems', 'medications', 'vitals', 'orders', 'followUps'],
};

/** Normalised department code, or null for "no department" -- the key favourites are stored under. */
export function departmentKey(departmentCode: string | null | undefined): string | null {
  const code = departmentCode?.trim().toUpperCase();
  return code ? code : null;
}

export function defaultFavoritesFor(departmentCode: string | null | undefined): readonly ChartTab[] {
  const code = departmentKey(departmentCode);
  return (code && DEPARTMENT_FAVORITES[code]) || GENERAL_FAVORITES;
}

export function favoritesStorageKey(userId: string | null | undefined, departmentCode: string | null | undefined): string {
  return `emr.chart.favorites.${userId ?? 'anonymous'}.${departmentKey(departmentCode) ?? 'GENERAL'}`;
}

/** The clinician's own list, or null when they have never changed it (or storage is unavailable). */
export function readFavorites(key: string, isTab: (value: string) => value is ChartTab): ChartTab[] | null {
  try {
    const raw = localStorage.getItem(key);
    const parsed: unknown = raw ? JSON.parse(raw) : null;
    return Array.isArray(parsed) ? parsed.filter((value): value is ChartTab => typeof value === 'string' && isTab(value)) : null;
  } catch {
    return null;
  }
}

export function writeFavorites(key: string, tabs: readonly ChartTab[]): void {
  try {
    localStorage.setItem(key, JSON.stringify(tabs));
  } catch {
    // Storage is full or blocked: the star still works until the chart is closed.
  }
}
