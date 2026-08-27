export interface DevelopmentActivity {
  id: string;
  planId: string;
  description: string;
  trainingCourseId: string | null;
  targetDate: string;
  status: string;
  completedAt: string | null;
  createdAt: string;
}

export interface CareerDevelopmentPlan {
  id: string;
  employeeId: string;
  employeeName: string;
  careerGoal: string;
  targetPositionId: string | null;
  status: string;
  notes: string | null;
  createdAt: string;
  activities: DevelopmentActivity[];
}

export interface CompetencyGap {
  competencyId: string;
  competencyName: string;
  isMandatory: boolean;
  employeeStatus: string;
  isGap: boolean;
}

export interface CareerDevelopmentGapAnalysis {
  employeeId: string;
  targetPositionId: string;
  competencies: CompetencyGap[];
}

export interface GapRecommendations {
  summary: string;
}

export interface CreateCareerDevelopmentPlanRequest {
  employeeId: string;
  careerGoal: string;
  targetPositionId: string | null;
  notes: string | null;
}

export interface UpdateCareerDevelopmentPlanRequest {
  careerGoal: string;
  targetPositionId: string | null;
  notes: string | null;
}
