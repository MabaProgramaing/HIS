export interface ExecutiveHrDashboard {
  periodStart: string;
  periodEnd: string;
  headcount: number;
  fte: number;
  vacancyRatePercent: number | null;
  turnoverRatePercent: number | null;
  retentionRatePercent: number | null;
  absenteeismRatePercent: number | null;
  overtimeHours: number;
  overtimeCost: number;
  laborCost: number;
  payrollCost: number;
  openRequisitionCount: number;
  trainingCompliancePercent: number | null;
  averagePerformanceRating: number | null;
  credentialCompliancePercent: number | null;
}

export interface HrReportSummary {
  summary: string;
}

export interface ClinicalStaffingByFacilityRow {
  facilityId: string;
  facilityName: string;
  currentHeadcount: number;
  currentFte: number;
}

export interface ClinicalStaffingByOrgUnitRow {
  orgUnitId: string;
  orgUnitName: string;
  orgUnitType: string;
  facilityId: string;
  facilityName: string | null;
  currentHeadcount: number;
  currentFte: number;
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

export interface SkillMixRow {
  jobId: string;
  jobName: string;
  currentHeadcount: number;
  percentOfTotal: number;
}

export interface ClinicalCoverageSummary {
  currentHeadcount: number;
  requiredHeadcount: number;
  gap: number;
}

export interface ClinicalWorkforceDashboard {
  periodStart: string;
  periodEnd: string;
  staffByFacility: ClinicalStaffingByFacilityRow[];
  staffByOrgUnit: ClinicalStaffingByOrgUnitRow[];
  coverage: StaffingCoverageRow[];
  skillMix: SkillMixRow[];
  credentialCompliancePercent: number | null;
  licenseExpirationsNext90Days: number;
  privilegeCompliancePercent: number | null;
  trainingCompliancePercent: number | null;
  nurseCoverage: ClinicalCoverageSummary | null;
  physicianCoverage: ClinicalCoverageSummary | null;
  onCallAssignmentCount: number;
  overtimeRiskFindingCount: number;
}

export interface PayrollDashboardTrendPoint {
  payrollRunNumber: string;
  payPeriodStart: string;
  payPeriodEnd: string;
  grossEarnings: number;
  netPay: number;
}

export interface PayrollDashboardDepartmentCostRow {
  orgUnitId: string;
  orgUnitName: string;
  totalCost: number;
}

export interface PayrollDashboardCostCenterCostRow {
  costCenterId: string | null;
  costCenterName: string;
  totalCost: number;
}

export interface PayrollDashboard {
  payrollRunId: string;
  payrollRunNumber: string;
  payPeriodStart: string;
  payPeriodEnd: string;
  grossPayroll: number;
  netPayroll: number;
  allowances: number;
  overtime: number;
  employerContributions: number;
  departmentCost: PayrollDashboardDepartmentCostRow[];
  costCenterCost: PayrollDashboardCostCenterCostRow[];
  grossVariancePercent: number | null;
  netVariancePercent: number | null;
  trend: PayrollDashboardTrendPoint[];
}

export interface ComplianceDashboard {
  credentialCompliancePercent: number | null;
  licenseExpirationsNext90Days: number;
  trainingCompliancePercent: number | null;
  vaccinationCompliancePercent: number | null;
  contractExpirationsNext90Days: number;
}
