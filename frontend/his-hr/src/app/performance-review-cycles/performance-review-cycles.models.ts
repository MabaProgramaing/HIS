export interface PerformanceReviewCycle {
  id: string;
  name: string;
  startDate: string;
  endDate: string;
  status: string;
  goalsWeight: number;
  competenciesWeight: number;
  behaviorWeight: number;
  attendanceWeight: number;
  createdAt: string;
}

export interface CreatePerformanceReviewCycleRequest {
  name: string;
  startDate: string;
  endDate: string;
  goalsWeight: number;
  competenciesWeight: number;
  behaviorWeight: number;
  attendanceWeight: number;
}

export interface UpdateCycleWeightsRequest {
  goalsWeight: number;
  competenciesWeight: number;
  behaviorWeight: number;
  attendanceWeight: number;
}
