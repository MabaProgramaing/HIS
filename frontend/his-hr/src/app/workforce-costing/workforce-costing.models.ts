export interface WorkforceCostingRow {
  orgUnitId: string;
  orgUnitName: string;
  costCenterId: string | null;
  costCenterName: string | null;
  salaryCost: number;
  overtimeCost: number;
  allowanceCost: number;
  insuranceCost: number;
  employerContributionCost: number;
  benefitCost: number;
  trainingCost: number;
  totalCost: number;
}

export interface WorkforceCostingReport {
  periodStart: string;
  periodEnd: string;
  recruitmentCostNote: string;
  rows: WorkforceCostingRow[];
}
