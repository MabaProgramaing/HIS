export interface WorkforceEstablishment {
  id: string;
  facilityId: string;
  facilityName: string;
  orgUnitId: string;
  orgUnitName: string;
  jobId: string;
  jobName: string;
  approvedHeadcount: number;
  filledHeadcount: number;
  budgetedSalaryTotal: number | null;
  effectiveFrom: string;
  effectiveTo: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreateWorkforceEstablishmentRequest {
  facilityId: string;
  orgUnitId: string;
  jobId: string;
  approvedHeadcount: number;
  effectiveFrom: string;
  budgetedSalaryTotal: number | null;
  effectiveTo: string | null;
}

export interface UpdateWorkforceEstablishmentRequest {
  id: string;
  approvedHeadcount: number;
  effectiveFrom: string;
  budgetedSalaryTotal: number | null;
  effectiveTo: string | null;
}
