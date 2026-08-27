export interface TurnoverRiskEmployee {
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  orgUnitName: string;
  tenureMonths: number;
  recentAbsenceDays: number;
  riskScore: number;
}

export interface StaffingCoverageRow {
  orgUnitId: string;
  orgUnitName: string;
  facilityId: string;
  jobId: string;
  jobName: string;
  metricType: string;
  requiredHeadcount: number;
  currentHeadcount: number;
  gap: number;
}

export interface PayrollAnomalyRow {
  costCenterId: string | null;
  costCenterName: string;
  latestPayrollRunNumber: string;
  latestTotal: number;
  trailingAverage: number;
  deviationPercent: number;
}

export interface PredictiveAnalyticsSummary {
  asOf: string;
  turnoverRisk: TurnoverRiskEmployee[];
  credentialRenewalRiskCount: number;
  trainingGapPercent: number | null;
  understaffingRisk: StaffingCoverageRow[];
  payrollAnomalies: PayrollAnomalyRow[];
  deferredCapabilities: string[];
}

export interface WorkforceRiskNarrative {
  summary: string;
}
