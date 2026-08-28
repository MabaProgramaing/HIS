/** `name` must match the GreenLand.Domain.Entities.Hr.PositionEmploymentType enum member exactly.
 * `translationKey` maps to `positions.employmentTypes.*` in the i18n catalogs. */
export const POSITION_EMPLOYMENT_TYPES = [
  { value: 1, name: 'FullTime', translationKey: 'fullTime' },
  { value: 2, name: 'PartTime', translationKey: 'partTime' },
  { value: 3, name: 'Contract', translationKey: 'contract' },
  { value: 4, name: 'Temporary', translationKey: 'temporary' },
  { value: 5, name: 'PerDiem', translationKey: 'perDiem' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PositionStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `positions.statuses.*` in the i18n catalogs. */
export const POSITION_STATUSES = [
  { name: 'Vacant', translationKey: 'vacant' },
  { name: 'Filled', translationKey: 'filled' },
  { name: 'Frozen', translationKey: 'frozen' },
  { name: 'Abolished', translationKey: 'abolished' },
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
