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
}

export const CARE_PLAN_CLOSE_STATUS_OPTIONS: CarePlanStatus[] = ['Achieved', 'NotAchieved', 'Discontinued'];
