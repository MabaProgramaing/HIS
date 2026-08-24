export interface PayrollBankBatch {
  id: string;
  payrollRunId: string;
  payrollRunNumber: string;
  batchNumber: string;
  bankName: string | null;
  status: string;
  generatedAt: string;
}

export interface PayrollBankPaymentLine {
  id: string;
  payrollBankBatchId: string;
  employeeId: string;
  employeeName: string;
  amount: number;
  bankAccountNumberSnapshot: string | null;
  status: string;
  rejectionReason: string | null;
}

export interface GeneratePayrollBankBatchRequest {
  payrollRunId: string;
  batchNumber: string;
  bankName: string | null;
}
