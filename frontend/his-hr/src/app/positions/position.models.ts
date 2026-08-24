/** `name` must match the GreenLand.Domain.Entities.Hr.PositionEmploymentType enum member exactly. */
export const POSITION_EMPLOYMENT_TYPES = [
  { value: 1, name: 'FullTime', label: 'Full-Time' },
  { value: 2, name: 'PartTime', label: 'Part-Time' },
  { value: 3, name: 'Contract', label: 'Contract' },
  { value: 4, name: 'Temporary', label: 'Temporary' },
  { value: 5, name: 'PerDiem', label: 'Per Diem' },
] as const;

export interface Position {
  id: string;
  code: string;
  jobId: string;
  jobName: string;
  facilityId: string;
  facilityName: string;
  orgUnitId: string;
  orgUnitName: string;
  costCenterId: string | null;
  costCenterName: string | null;
  jobGradeId: string | null;
  jobGradeName: string | null;
  fte: number;
  budgetedSalary: number | null;
  employmentType: string;
  reportingPositionId: string | null;
  reportingPositionCode: string | null;
  functionalManagerPositionId: string | null;
  functionalManagerPositionCode: string | null;
  status: string;
  isTemporary: boolean;
  isActingRole: boolean;
  isBudgeted: boolean;
  isActive: boolean;
  createdAt: string;
}

export interface CreatePositionRequest {
  code: string;
  jobId: string;
  facilityId: string;
  orgUnitId: string;
  employmentType: number;
  costCenterId: string | null;
  jobGradeId: string | null;
  fte: number;
  budgetedSalary: number | null;
  reportingPositionId: string | null;
  functionalManagerPositionId: string | null;
  isTemporary: boolean;
  isActingRole: boolean;
  isBudgeted: boolean;
}

export interface UpdatePositionRequest {
  id: string;
  jobId: string;
  orgUnitId: string;
  employmentType: number;
  costCenterId: string | null;
  jobGradeId: string | null;
  fte: number;
  budgetedSalary: number | null;
  reportingPositionId: string | null;
  functionalManagerPositionId: string | null;
  isTemporary: boolean;
  isActingRole: boolean;
  isBudgeted: boolean;
}
