export interface WorkforcePlanningRow {
  orgUnitId: string;
  orgUnitName: string;
  facilityId: string;
  facilityName: string | null;
  currentHeadcount: number;
  currentFte: number;
  requiredHeadcount: number;
  requiredFte: number | null;
  vacancies: number;
  turnoverRatePercent: number | null;
  absenceRatePercent: number | null;
  overtimeHours: number;
  overtimeCost: number;
  retirementRiskHeadcount: number;
  laborCost: number;
}

export interface WorkforcePlanningSummary {
  periodStart: string;
  periodEnd: string;
  retirementAge: number;
  retirementRiskWindowYears: number;
  rows: WorkforcePlanningRow[];
}
