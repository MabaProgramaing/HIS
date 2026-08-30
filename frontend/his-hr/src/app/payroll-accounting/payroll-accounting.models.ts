export interface PayrollAccountMapping {
  id: string;
  componentType: string | null;
  payrollComponentId: string | null;
  payrollComponentName: string | null;
  costCenterId: string | null;
  costCenterName: string | null;
  accountCode: string;
  accountName: string;
  isActive: boolean;
}

export interface CreatePayrollAccountMappingRequest {
  componentType: number | null;
  payrollComponentId: string | null;
  costCenterId: string | null;
  accountCode: string;
  accountName: string;
}

export interface PayrollJournalEntry {
  id: string;
  payrollRunId: string;
  payrollRunNumber: string;
  batchNumber: string;
  checksum: string;
  status: string;
  postedAt: string;
  exportedAt: string | null;
  totalDebits: number;
  totalCredits: number;
}

export interface PayrollJournalLine {
  id: string;
  payrollJournalEntryId: string;
  accountCode: string;
  accountName: string;
  debitAmount: number;
  creditAmount: number;
  employeeId: string | null;
  payrollComponentId: string | null;
}
