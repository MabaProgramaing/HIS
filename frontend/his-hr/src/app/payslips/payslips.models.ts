export interface Payslip {
  id: string;
  payrollRunId: string;
  employeeId: string;
  employeeName: string;
  positionId: string;
  baseSalarySnapshot: number;
  grossEarnings: number;
  totalDeductions: number;
  totalEmployerContributions: number;
  netPay: number;
  ytdGrossEarnings: number;
  ytdTotalDeductions: number;
  ytdNetPay: number;
  status: string;
  voidReason: string | null;
  reverseReason: string | null;
}

export interface PayslipLine {
  id: string;
  payslipId: string;
  payrollComponentId: string | null;
  componentCodeSnapshot: string;
  componentNameSnapshot: string;
  componentType: string;
  amount: number;
}

export interface AddManualPayslipLineRequest {
  payrollComponentId: string;
  amount: number;
  leaveTypeId: string | null;
  encashedDays: number | null;
}
