export type CarePlanStatus = 'Active' | 'Achieved' | 'NotAchieved' | 'Discontinued';

export interface CarePlan {
  id: string;
  patientId: string;
  encounterId: string | null;
  problemDescription: string;
  goal: string;
  target: string | null;
  intervention: string;
  responsiblePersonId: string | null;
  responsibleTeam: string | null;
  responsibleTeamItemId: string | null;
  responsibleTeamName: string | null;
  plannedDate: string | null;
  reviewDate: string | null;
  progress: string | null;
  outcome: string | null;
  status: CarePlanStatus;
  createdByUserId: string;
  /** The plan's measured goal on an outcome instrument, with the patient's progress against it. */
  outcomeTarget: CarePlanOutcomeTarget | null;
}

export interface CarePlanOutcomeTarget {
  instrumentCode: string;
  shortName: string;
  targetScore: number;
  targetDate: string | null;
  higherIsBetter: boolean;
  baselineScore: number | null;
  baselineAt: string | null;
  latestScore: number | null;
  latestAt: string | null;
  reached: boolean;
}

/** How far the patient has come from where the plan began towards its target, 0..1 (null without two scores). */
export function goalProgress(target: CarePlanOutcomeTarget): number | null {
  if (target.baselineScore === null || target.latestScore === null) {
    return null;
  }
  if (target.reached) {
    return 1;
  }
  const span = target.targetScore - target.baselineScore;
  if (span === 0) {
    return 0;
  }
  return Math.min(1, Math.max(0, (target.latestScore - target.baselineScore) / span));
}

export interface CreateCarePlanRequest {
  patientId: string;
  problemDescription: string;
  goal: string;
  intervention: string;
  encounterId: string | null;
  target: string | null;
  responsiblePersonId: string | null;
  responsibleTeam: string | null;
  responsibleTeamItemId: string | null;
  plannedDate: string | null;
  reviewDate: string | null;
  outcomeInstrumentCode?: string | null;
  outcomeTargetScore?: number | null;
  outcomeTargetDate?: string | null;
}

export const CARE_PLAN_CLOSE_STATUS_OPTIONS: CarePlanStatus[] = ['Achieved', 'NotAchieved', 'Discontinued'];
