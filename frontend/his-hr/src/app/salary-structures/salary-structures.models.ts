export interface SalaryBand {
  id: string;
  jobGradeId: string;
  jobGradeName: string;
  facilityId: string | null;
  facilityName: string | null;
  minSalary: number;
  midSalary: number;
  maxSalary: number;
  isActive: boolean;
  createdAt: string;
}

export interface SalaryStep {
  id: string;
  salaryBandId: string;
  stepNumber: number;
  amount: number;
  isActive: boolean;
}

export interface EmployeeCompensationSummary {
  employeeId: string;
  employeeName: string;
  currentSalary: number;
  salaryBandId: string | null;
  bandMinSalary: number | null;
  bandMidSalary: number | null;
  bandMaxSalary: number | null;
  compaRatio: number | null;
  currentSalaryStepId: string | null;
  currentStepNumber: number | null;
  nextSalaryStepId: string | null;
  nextStepNumber: number | null;
}

export interface CreateSalaryBandRequest {
  jobGradeId: string;
  facilityId: string | null;
  minSalary: number;
  midSalary: number;
  maxSalary: number;
}

export interface CreateSalaryStepRequest {
  salaryBandId: string;
  stepNumber: number;
  amount: number;
}
