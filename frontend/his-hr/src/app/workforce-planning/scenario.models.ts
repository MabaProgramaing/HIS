export interface WorkforcePlanningScenario {
  id: string;
  name: string;
  facilityId: string | null;
  facilityName: string | null;
  orgUnitId: string | null;
  orgUnitName: string | null;
  periodStart: string;
  periodEnd: string;
  assumedAnnualAttritionRatePercent: number;
  plannedNetHeadcountChange: number;
  assumedAverageAnnualSalary: number | null;
  notes: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreateWorkforcePlanningScenarioRequest {
  name: string;
  facilityId: string | null;
  orgUnitId: string | null;
  periodStart: string;
  periodEnd: string;
  assumedAnnualAttritionRatePercent: number;
  plannedNetHeadcountChange: number;
  assumedAverageAnnualSalary: number | null;
  notes: string | null;
}

export interface UpdateWorkforcePlanningScenarioRequest {
  id: string;
  name: string;
  periodStart: string;
  periodEnd: string;
  assumedAnnualAttritionRatePercent: number;
  plannedNetHeadcountChange: number;
  assumedAverageAnnualSalary: number | null;
  notes: string | null;
}

export interface WorkforcePlanningScenarioComparison {
  scenarioId: string;
  name: string;
  facilityId: string | null;
  facilityName: string | null;
  orgUnitId: string | null;
  orgUnitName: string | null;
  periodStart: string;
  periodEnd: string;
  assumedAnnualAttritionRatePercent: number;
  plannedNetHeadcountChange: number;
  assumedAverageAnnualSalary: number | null;
  currentHeadcount: number;
  currentAnnualLaborCost: number;
  projectedHeadcount: number;
  projectedAnnualLaborCost: number;
}
