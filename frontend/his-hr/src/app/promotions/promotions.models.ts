export interface PromotionHistory {
  assignmentId: string;
  employeeId: string;
  employeeName: string;
  positionId: string;
  positionCode: string;
  effectiveFrom: string;
  effectiveTo: string | null;
  reason: string | null;
  createdAt: string;
}

export interface PromoteEmployeeRequest {
  employeeId: string;
  newPositionId: string;
  newManagerId: string | null;
  effectiveDate: string;
  reason: string | null;
  proposedSalary: number | null;
  justification: string | null;
  departmentBudgetAmount: number | null;
}

export interface PromoteEmployeeResult {
  employeeId: string;
  newPositionId: string;
  newContractId: string;
  compensationChangeRequestId: string | null;
}
